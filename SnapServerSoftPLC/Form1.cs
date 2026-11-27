using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Extensions.Logging;
using SnapServerSoftPLC.Diagnostics;
using SnapServerSoftPLC.UI;

namespace SnapServerSoftPLC
{
    public partial class Form1 : Form
    {
        private const int MaxLogLines = 1000;
        private const int MaxMessagesPerDrain = 500;

        private PLCManager plcManager;
        private readonly HealthMonitor healthMonitor;
        private readonly ILogger uiLog = AppLog.CreateLogger("UI");
        private readonly int uiThreadId = Environment.CurrentManagedThreadId;

        /// <summary>One row of the on-screen log (F014: drawn with a level icon).</summary>
        private sealed record LogEntry(DateTime Time, LogLevel Level, string Message)
        {
            public override string ToString() => $"[{Time:HH:mm:ss}] {Message}";
        }

        // Status messages arrive from any thread (UI, snap7 native threads, timers). They are only
        // queued there and shown by the UI thread, so no producer ever waits for the UI (F001 S2).
        private readonly ConcurrentQueue<LogEntry> pendingStatus = new();
        private volatile bool closing;
        private string? lastTimerError;

        // Visual style (F014)
        private readonly ToolTip toolTips = new();
        private ImageList? variableIcons;
        private Bitmap? dotRunning, dotStopped;
        private Font? listTitleFont;
        private bool? shownRunningState;

        // Smallest useful pane sizes (F012). Set here, not in the designer: SplitContainer can throw
        // when minimum sizes are applied before the control has its final size.
        private const int DataBlocksPaneMin = 200, VariablesPaneMin = 300, DataAreaMin = 150, LogPaneMin = 50;
        private const int CommentColumnMin = 80;
        private readonly WindowLayout? savedLayout;

        public Form1()
        {
            InitializeComponent();
            ApplyVisualStyle();
            SetUpLogContextMenu();
            SetUpVariablesContextMenu();

            splitData.Panel1MinSize = DataBlocksPaneMin;
            splitData.Panel2MinSize = VariablesPaneMin;
            splitMain.Panel1MinSize = DataAreaMin;
            splitMain.Panel2MinSize = LogPaneMin;
            lstVariables.Resize += (s, e) => FitCommentColumn();
            savedLayout = WindowLayout.Load(uiLog);
            RestoreWindowBounds();

            plcManager = new PLCManager();
            plcManager.StatusReported += PLCManager_StatusReported;
            // Messages raised while the manager was being created (configuration load, auto-start) - F015
            foreach (var early in plcManager.TakeEarlyReports())
                pendingStatus.Enqueue(new LogEntry(early.Time, early.Level, early.Message));
            plcManager.DataBlocksChanged += PLCManager_DataBlocksChanged;
            healthMonitor = new HealthMonitor(AppLog.CreateLogger("Health"), plcManager.GetHealthSummary, TimeSpan.FromSeconds(60));

            RefreshDataBlocksList();
            timerStatus.Start();

            // Update UI to reflect current PLC state (in case it auto-started)
            UpdateUIForPLCState();
        }

        private void PLCManager_StatusReported(object? sender, StatusReport report)
        {
            Enqueue(new LogEntry(report.Time, report.Level, report.Message));
        }

        private void Enqueue(LogEntry entry)
        {
            pendingStatus.Enqueue(entry);
            if (Environment.CurrentManagedThreadId == uiThreadId && IsHandleCreated && !closing)
                DrainStatusMessages();
        }

        private void PLCManager_DataBlocksChanged(object? sender, EventArgs e)
        {
            if (Environment.CurrentManagedThreadId == uiThreadId)
            {
                if (!closing && !IsDisposed)
                    RefreshDataBlocksList();
                return;
            }

            // Never block a background thread on the UI; post the refresh instead.
            if (closing || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(RefreshDataBlocksList));
            }
            catch (InvalidOperationException) { /* window handle gone or form disposed while closing */ }
        }

        /// <summary>A message from the window itself; its level comes from its wording.</summary>
        private void LogMessage(string message)
        {
            Enqueue(new LogEntry(DateTime.Now, PLCManager.ClassifyStatus(message, null), message));
        }

        /// <summary>Shows queued messages in the log list (at most 1,000 rows) and the status bar.</summary>
        private void DrainStatusMessages()
        {
            if (pendingStatus.IsEmpty) return;

            // Follow new messages only if the end of the log is visible, so reading older lines isn't interrupted.
            int visibleRows = Math.Max(1, lstLog.ClientSize.Height / Math.Max(1, lstLog.ItemHeight));
            bool followEnd = lstLog.Items.Count == 0 || lstLog.TopIndex + visibleRows >= lstLog.Items.Count - 1;

            LogEntry? last = null;
            int count = 0;
            lstLog.BeginUpdate();
            try
            {
                while (count < MaxMessagesPerDrain && pendingStatus.TryDequeue(out var entry))
                {
                    lstLog.Items.Add(entry);
                    last = entry;
                    count++;
                }
                while (lstLog.Items.Count > MaxLogLines)
                    lstLog.Items.RemoveAt(0);
                if (followEnd && lstLog.Items.Count > 0)
                    lstLog.TopIndex = lstLog.Items.Count - 1;
            }
            finally
            {
                lstLog.EndUpdate();
            }

            if (last != null)
            {
                statusLabel.Text = last.Message;
                statusLabel.Image = LevelIcon(last.Level);
            }
        }

        private void SetUpLogContextMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open log folder", IconFactory.Get(Glyphs.Folder, Palette.Blue, Scale(16)), (s, e) => AppPaths.OpenLogFolder());
            menu.Items.Add("Copy", IconFactory.Get(Glyphs.Copy, Palette.Text, Scale(16)), (s, e) => CopyLog());
            menu.Items.Add("Clear view", null, (s, e) => lstLog.Items.Clear());
            lstLog.ContextMenuStrip = menu;
            lstLog.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.C) { CopyLog(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.A)
                {
                    lstLog.BeginUpdate();
                    for (int i = 0; i < lstLog.Items.Count; i++) lstLog.SetSelected(i, true);
                    lstLog.EndUpdate();
                    e.SuppressKeyPress = true;
                }
            };
        }

        /// <summary>Copies the selected log rows, or all of them when nothing is selected.</summary>
        private void CopyLog()
        {
            var rows = lstLog.SelectedItems.Count > 0 ? lstLog.SelectedItems.Cast<object>() : lstLog.Items.Cast<object>();
            string text = string.Join(Environment.NewLine, rows.Select(r => r.ToString()));
            if (text.Length > 0)
                Clipboard.SetText(text);
        }

        // ---- Visual style (F014) ----

        private int Scale(int pixelsAt96Dpi) => IconFactory.Scale(this, pixelsAt96Dpi);

        private Bitmap? LevelIcon(LogLevel level) => level switch
        {
            >= LogLevel.Error => IconFactory.Get(Glyphs.Error, Palette.Red, Scale(16)),
            LogLevel.Warning => IconFactory.Get(Glyphs.Warning, Palette.Amber, Scale(16)),
            _ => IconFactory.Get(Glyphs.Info, Palette.Blue, Scale(16))
        };

        // Measuring must not use EndEllipsis: with an empty proposed size it measures (almost) nothing.
        private const TextFormatFlags MeasureFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        /// <summary>Icons, colours and owner-drawing for the main window. Called once after InitializeComponent.</summary>
        private void ApplyVisualStyle()
        {
            // Header actions (fixed size); Start/Stop colours follow the PLC state (ApplyPlcState)
            ButtonStyler.Apply(btnStartPLC, Glyphs.Start, Palette.Green, autoSize: false);
            ButtonStyler.Apply(btnStopPLC, Glyphs.Stop, Palette.Red, autoSize: false);
            ButtonStyler.Apply(btnNetworkConfig, Glyphs.Network, Palette.Text, autoSize: false);

            // Data block and variable actions (grow to fit their text)
            ButtonStyler.Apply(btnAddDataBlock, Glyphs.Add, Palette.Text);
            ButtonStyler.Apply(btnRemoveDataBlock, Glyphs.Delete, Palette.Red);
            ButtonStyler.Apply(btnEditDataBlock, Glyphs.Edit, Palette.Text);
            ButtonStyler.Apply(btnCopyDataBlock, Glyphs.Copy, Palette.Text);
            ButtonStyler.Apply(btnDbSimulation, Glyphs.Start, Palette.Blue);
            ButtonStyler.Apply(btnAddVariable, Glyphs.Add, Palette.Text);
            ButtonStyler.Apply(btnGroupAddVariable, Glyphs.Group, Palette.Text);
            ButtonStyler.Apply(btnUpdateValue, Glyphs.SetValue, Palette.Text);
            ButtonStyler.Apply(btnEditVariable, Glyphs.Edit, Palette.Text);
            ButtonStyler.Apply(btnDeleteVariable, Glyphs.Delete, Palette.Red);
            ButtonStyler.Apply(btnSimulation, Glyphs.SimulationSettings, Palette.Blue);

            toolTips.SetToolTip(btnStartPLC, "Start the S7 server");
            toolTips.SetToolTip(btnStopPLC, "Stop the S7 server");
            toolTips.SetToolTip(btnNetworkConfig, "Port, bind address, rack/slot and auto-start");
            toolTips.SetToolTip(btnAddDataBlock, "Add a data block");
            toolTips.SetToolTip(btnRemoveDataBlock, "Remove the selected data block");
            toolTips.SetToolTip(btnEditDataBlock, "Rename or resize the selected data block");
            toolTips.SetToolTip(btnCopyDataBlock, "Copy the selected data block with its variables");
            toolTips.SetToolTip(btnDbSimulation, "Start or stop simulating every variable of the selected data block");
            toolTips.SetToolTip(btnAddVariable, "Add a variable to the selected data block");
            toolTips.SetToolTip(btnGroupAddVariable, "Add several variables at once");
            toolTips.SetToolTip(btnUpdateValue, "Set or reset the value of the selected variables");
            toolTips.SetToolTip(btnEditVariable, "Change name, type, address or comment");
            toolTips.SetToolTip(btnDeleteVariable, "Delete the selected variable");
            toolTips.SetToolTip(btnSimulation, "Configure value simulation for the selected variables");

            // Status strip: white panel with a thin border, icon labels
            dotRunning = IconFactory.Dot(Palette.Green, Scale(14));
            dotStopped = IconFactory.Dot(Palette.Disabled, Scale(14));
            SetLabelIcon(lblStatus, dotStopped);
            SetLabelIcon(lblClients, IconFactory.Get(Glyphs.Clients, Palette.Text, Scale(16)));
            SetLabelIcon(lblSimulation, IconFactory.Get(Glyphs.Simulated, Palette.Disabled, Scale(16)));
            lblServerStatus.ForeColor = Palette.SubtleText;
            lblClients.ForeColor = Palette.SubtleText;
            lblSimulation.ForeColor = Palette.SubtleText;
            panelStatus.Paint += (s, e) =>
            {
                using var pen = new Pen(Palette.Border);
                e.Graphics.DrawRectangle(pen, 0, 0, panelStatus.Width - 1, panelStatus.Height - 1);
            };
            panelHeader.Resize += (s, e) => LayoutHeader();

            // Lists
            listTitleFont = new Font("Segoe UI Semibold", lstDataBlocks.Font.SizeInPoints);
            lstDataBlocks.ItemHeight = Scale(26);
            lstDataBlocks.DrawItem += DrawDataBlockItem;
            lstLog.ItemHeight = Scale(22);
            lstLog.DrawItem += DrawLogItem;
            // Owner-drawn rows place badges relative to the right edge: repaint whole rows when the width
            // changes, or old badges stay behind (the list only repaints the newly exposed strip).
            lstDataBlocks.Resize += (s, e) => lstDataBlocks.Invalidate();
            lstLog.Resize += (s, e) => lstLog.Invalidate();

            variableIcons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(Scale(16), Scale(16)) };
            var simulatedIcon = IconFactory.Get(Glyphs.Simulated, Palette.Blue, Scale(16));
            var staticIcon = IconFactory.Get(Glyphs.Static, Palette.SubtleText, Scale(16));
            if (simulatedIcon != null && staticIcon != null)
            {
                variableIcons.Images.Add("sim", simulatedIcon);
                variableIcons.Images.Add("static", staticIcon);
                lstVariables.SmallImageList = variableIcons;
            }

            // Status bar
            statusLabel.Image = IconFactory.Get(Glyphs.Info, Palette.Blue, Scale(16));
            statusLabel.ImageAlign = ContentAlignment.MiddleLeft;
            statusLabel.TextImageRelation = TextImageRelation.ImageBeforeText;
            statusLogFolder.Image = IconFactory.Get(Glyphs.Folder, Palette.Blue, Scale(16));
        }

        /// <summary>
        /// Icon at the left, text at the right of a label sized to fit both exactly. (A Label's own image
        /// placement ignores padding, so the size is set explicitly.) Without icons the label stays plain.
        /// </summary>
        private void SetLabelIcon(Label label, Image? image)
        {
            label.Image = image;
            label.ImageAlign = ContentAlignment.MiddleLeft;
            label.TextAlign = ContentAlignment.MiddleRight;
            FitIconLabel(label);
        }

        private void FitIconLabel(Label label)
        {
            var text = TextRenderer.MeasureText(label.Text, label.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int iconWidth = label.Image == null ? 0 : label.Image.Width + Scale(6);
            label.AutoSize = false;
            label.Size = new Size(iconWidth + text.Width + Scale(2), Math.Max(label.Image?.Height ?? 0, text.Height) + Scale(4));
        }

        /// <summary>Start/Stop buttons and the status strip follow the PLC state (F014 D2).</summary>
        private void ApplyPlcState(bool running)
        {
            shownRunningState = running;
            if (running)
            {
                ButtonStyler.SetNormal(btnStartPLC, Glyphs.Start, Palette.Green);
                ButtonStyler.SetPrimary(btnStopPLC, Glyphs.Stop, Palette.Red);
            }
            else
            {
                ButtonStyler.SetPrimary(btnStartPLC, Glyphs.Start, Palette.Green);
                ButtonStyler.SetNormal(btnStopPLC, Glyphs.Stop, Palette.Red);
            }
            btnStartPLC.Enabled = !running;
            btnStopPLC.Enabled = running;

            lblStatus.Text = running ? "Running" : "Stopped";
            lblStatus.ForeColor = running ? Palette.Green : Palette.SubtleText;
            SetLabelIcon(lblStatus, running ? dotRunning : dotStopped);

            try
            {
                var (port, _, _, bindAddress, _, _) = plcManager.GetConfiguration();
                lblServerStatus.Text = $"{(bindAddress == "0.0.0.0" ? "all interfaces" : bindAddress)} : {port}";
            }
            catch (Exception ex)
            {
                uiLog.LogWarning(ex, "Could not read the server endpoint");
            }

            UpdateStatusStrip();
            LayoutHeader();
        }

        /// <summary>Client count and simulation state, refreshed by the status timer.</summary>
        private void UpdateStatusStrip()
        {
            var status = plcManager.GetServerStatus();
            int clients = status.IsRunning ? status.ClientsCount : 0;
            string clientsText = clients == 1 ? "1 client" : $"{clients} clients";
            bool simulationOn = plcManager.IsSimulationRunning && plcManager.SimulatedVariableCount > 0;
            string simulationText = simulationOn ? "Simulation on" : "Simulation off";

            bool changed = lblClients.Text != clientsText || lblSimulation.Text != simulationText;
            if (lblClients.Text != clientsText)
            {
                lblClients.Text = clientsText;
                lblClients.ForeColor = clients > 0 ? Palette.Text : Palette.SubtleText;
                FitIconLabel(lblClients);
            }
            if (lblSimulation.Text != simulationText)
            {
                lblSimulation.Text = simulationText;
                lblSimulation.ForeColor = simulationOn ? Palette.Blue : Palette.SubtleText;
                SetLabelIcon(lblSimulation, IconFactory.Get(Glyphs.Simulated, simulationOn ? Palette.Blue : Palette.Disabled, Scale(16)));
            }
            if (status.IsRunning != shownRunningState)
                ApplyPlcState(status.IsRunning); // e.g. stopped elsewhere
            else if (changed)
                LayoutHeader();
        }

        /// <summary>
        /// The status strip sits beside the buttons when it fits, and below them on narrow windows,
        /// so nothing is ever cut off. The header height follows.
        /// </summary>
        private void LayoutHeader()
        {
            int margin = Scale(14), gap = Scale(12);
            int stripHeight = btnStartPLC.Height;
            int needed = panelStatus.GetPreferredSize(Size.Empty).Width;
            int sideLeft = btnNetworkConfig.Right + gap;
            int sideWidth = panelHeader.ClientSize.Width - margin - sideLeft;

            int headerHeight;
            if (sideWidth >= needed)
            {
                panelStatus.SetBounds(sideLeft, btnStartPLC.Top, sideWidth, stripHeight);
                headerHeight = btnStartPLC.Bottom + margin;
            }
            else
            {
                int top = btnStartPLC.Bottom + Scale(8);
                panelStatus.SetBounds(btnStartPLC.Left, top, panelHeader.ClientSize.Width - margin - btnStartPLC.Left, stripHeight);
                headerHeight = top + stripHeight + margin;
            }
            if (panelHeader.Height != headerHeight)
                panelHeader.Height = headerHeight;
            panelStatus.Invalidate();
        }

        /// <summary>Data block row: icon, name, size, simulation badge and online/offline badge.</summary>
        private void DrawDataBlockItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstDataBlocks.Items.Count) return;
            var g = e.Graphics;
            var bounds = e.Bounds;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(selected ? Palette.Selection : lstDataBlocks.BackColor))
                g.FillRectangle(back, bounds);

            string text = lstDataBlocks.Items[e.Index]?.ToString() ?? "";
            int icon = Scale(16), pad = Scale(8);
            int iconTop = bounds.Top + (bounds.Height - icon) / 2;
            var font = lstDataBlocks.Font;
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            int x = bounds.Left + pad;
            var blockIcon = IconFactory.Get(Glyphs.DataBlock, Palette.Text, icon);
            if (blockIcon != null) { g.DrawImage(blockIcon, x, iconTop, icon, icon); x += icon + Scale(6); }

            PLCDataBlock? block = null;
            if (text.StartsWith("DB") && int.TryParse(text.Split(' ')[0].Substring(2), out int number))
                block = plcManager.GetDataBlock(number);
            if (block == null)
            {
                TextRenderer.DrawText(g, text, font, new Rectangle(x, bounds.Top, bounds.Right - x, bounds.Height), Palette.Text, flags);
                return;
            }

            // Badges from the right: online/offline, then simulation
            int right = bounds.Right - pad;
            string state = block.IsRegistered ? "online" : "offline";
            int stateWidth = TextRenderer.MeasureText(g, state, font, Size.Empty, MeasureFlags).Width;
            TextRenderer.DrawText(g, state, font, new Rectangle(right - stateWidth, bounds.Top, stateWidth, bounds.Height), Palette.SubtleText, flags);
            right -= stateWidth + Scale(2);
            var stateIcon = block.IsRegistered
                ? IconFactory.Get(Glyphs.Online, Palette.Green, icon)
                : IconFactory.Get(Glyphs.Offline, Palette.Disabled, icon);
            if (stateIcon != null) { g.DrawImage(stateIcon, right - icon, iconTop, icon, icon); right -= icon; }
            if (block.HasSimulatedVariables)
            {
                var simIcon = IconFactory.Get(Glyphs.Simulated, block.IsSimulating ? Palette.Blue : Palette.Disabled, icon);
                if (simIcon != null) { right -= Scale(10) + icon; g.DrawImage(simIcon, right, iconTop, icon, icon); }
            }

            // Name and size in the remaining width
            int nameRight = right - Scale(10);
            string title = $"DB{block.Number}  {block.Name}";
            int titleWidth = Math.Min(TextRenderer.MeasureText(g, title, listTitleFont ?? font, Size.Empty, MeasureFlags).Width, Math.Max(0, nameRight - x));
            TextRenderer.DrawText(g, title, listTitleFont ?? font, new Rectangle(x, bounds.Top, titleWidth, bounds.Height), Palette.Text, flags);
            int sizeLeft = x + titleWidth + Scale(10);
            if (nameRight - sizeLeft > Scale(30))
                TextRenderer.DrawText(g, $"{block.Size} B", font, new Rectangle(sizeLeft, bounds.Top, nameRight - sizeLeft, bounds.Height), Palette.SubtleText, flags);

            if ((e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0)
                e.DrawFocusRectangle();
        }

        /// <summary>Log row: level icon, time, message (errors in red).</summary>
        private void DrawLogItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstLog.Items.Count) return;
            if (lstLog.Items[e.Index] is not LogEntry entry) return;
            var g = e.Graphics;
            var bounds = e.Bounds;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(selected ? Palette.Selection : lstLog.BackColor))
                g.FillRectangle(back, bounds);

            int icon = Scale(16), pad = Scale(6);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int x = bounds.Left + pad;
            var levelIcon = LevelIcon(entry.Level);
            if (levelIcon != null) { g.DrawImage(levelIcon, x, bounds.Top + (bounds.Height - icon) / 2, icon, icon); x += icon + pad; }

            string time = entry.Time.ToString("HH:mm:ss");
            int timeWidth = TextRenderer.MeasureText(g, time, lstLog.Font, Size.Empty, MeasureFlags).Width;
            TextRenderer.DrawText(g, time, lstLog.Font, new Rectangle(x, bounds.Top, timeWidth, bounds.Height), Palette.SubtleText, flags);
            x += timeWidth + Scale(8);
            TextRenderer.DrawText(g, entry.Message, lstLog.Font, new Rectangle(x, bounds.Top, Math.Max(0, bounds.Right - x - pad), bounds.Height),
                entry.Level >= LogLevel.Error ? Palette.Red : Palette.Text, flags);
        }

        private void statusLogFolder_Click(object? sender, EventArgs e)
        {
            AppPaths.OpenLogFolder();
        }

        /// <summary>Tells the user when the previous session ended without a normal shutdown.</summary>
        private void Form1_Shown(object? sender, EventArgs e)
        {
            RestoreSplitters();

            if (!AppLog.IsFileLoggingActive)
                LogMessage($"Warning: file logging is not available ({AppLog.InitializationError})");

            var previous = SessionMarker.PreviousSession;
            if (previous == null) return;

            LogMessage("Warning: " + previous.Summary + " See the log folder for details.");
            statusLogFolder.Text = "Previous session ended unexpectedly - open log folder";
            statusLogFolder.ForeColor = Palette.Amber;
            statusLogFolder.LinkColor = Palette.Amber;
            statusLogFolder.Image = IconFactory.Get(Glyphs.Warning, Palette.Amber, Scale(16));

            // A modal message only for a recorded failure; stopping the debugger is routine.
            if (previous.HadFailure)
            {
                var answer = MessageBox.Show(
                    previous.Summary + "\n\nOpen the log folder?",
                    "Snap7 Soft PLC - Previous session crashed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer == DialogResult.Yes)
                    AppPaths.OpenLogFolder();
            }
        }

        // ---- Window layout (F012) ----

        /// <summary>Applies the saved size and position, unless it would be off every connected screen.</summary>
        private void RestoreWindowBounds()
        {
            if (savedLayout == null)
            {
                FitDefaultSizeToScreen();
                return;
            }

            if (savedLayout.IsOnScreen())
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = savedLayout.Bounds; // MinimumSize still applies
            }
            if (savedLayout.Maximized)
                WindowState = FormWindowState.Maximized;
        }

        /// <summary>
        /// First start (no saved layout): the designer size is the default arrangement. On a screen too
        /// small for it, shrink to 95 % of the working area; the panes keep their proportions and the log its height.
        /// </summary>
        private void FitDefaultSizeToScreen()
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int maxWidth = (int)(area.Width * 0.95), maxHeight = (int)(area.Height * 0.95);
            if (Width <= maxWidth && Height <= maxHeight)
                return;
            Size = new Size(Math.Max(MinimumSize.Width, Math.Min(Width, maxWidth)),
                            Math.Max(MinimumSize.Height, Math.Min(Height, maxHeight)));
        }

        /// <summary>Applies the saved splitter positions once the window has its final size.</summary>
        private void RestoreSplitters()
        {
            try
            {
                if (savedLayout != null)
                {
                    if (savedLayout.DataSplitRatio > 0 && savedLayout.DataSplitRatio < 1)
                    {
                        splitData.SplitterDistance = ClampSplitter(
                            (int)Math.Round(savedLayout.DataSplitRatio * splitData.Width),
                            splitData.Panel1MinSize, splitData.Width - splitData.Panel2MinSize - splitData.SplitterWidth);
                    }
                    if (savedLayout.LogHeight > 0)
                    {
                        splitMain.SplitterDistance = ClampSplitter(
                            splitMain.Height - splitMain.SplitterWidth - savedLayout.LogHeight,
                            splitMain.Panel1MinSize, splitMain.Height - splitMain.Panel2MinSize - splitMain.SplitterWidth);
                    }
                }
            }
            catch (Exception ex)
            {
                uiLog.LogWarning(ex, "Could not restore the splitter positions");
            }
            FitCommentColumn();
        }

        private static int ClampSplitter(int value, int min, int max) =>
            max < min ? min : Math.Min(Math.Max(value, min), max);

        /// <summary>Saves size, position, maximized state and splitters for the next start.</summary>
        private void SaveWindowLayout()
        {
            try
            {
                var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                bool minimized = WindowState == FormWindowState.Minimized;
                var layout = new WindowLayout
                {
                    Left = bounds.Left,
                    Top = bounds.Top,
                    Width = bounds.Width,
                    Height = bounds.Height,
                    Maximized = WindowState == FormWindowState.Maximized,
                    // While minimized the panes may have no real size; keep what was saved before.
                    DataSplitRatio = !minimized && splitData.Width > 0
                        ? (double)splitData.SplitterDistance / splitData.Width
                        : savedLayout?.DataSplitRatio ?? 0,
                    LogHeight = !minimized && splitMain.Panel2.Height > 0
                        ? splitMain.Panel2.Height
                        : savedLayout?.LogHeight ?? 0
                };
                layout.Save(uiLog);
            }
            catch (Exception ex)
            {
                uiLog.LogWarning(ex, "Could not save the window layout");
            }
        }

        /// <summary>Gives the Comment column whatever width the other columns leave (F012 D4).</summary>
        private void FitCommentColumn()
        {
            int others = 0;
            foreach (ColumnHeader column in lstVariables.Columns)
            {
                if (column != colVarComment)
                    others += column.Width;
            }

            int width = Math.Max(CommentColumnMin, lstVariables.ClientSize.Width - others);
            if (colVarComment.Width != width)
                colVarComment.Width = width;
        }

        private void btnStartPLC_Click(object sender, EventArgs e)
        {
            plcManager.StartPLC();
            ApplyPlcState(plcManager.IsRunning);
        }

        private void btnStopPLC_Click(object sender, EventArgs e)
        {
            plcManager.StopPLC();
            ApplyPlcState(plcManager.IsRunning);
        }

        private void btnAddDataBlock_Click(object sender, EventArgs e)
        {
            using (var dialog = new AddDataBlockDialog())
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    if (plcManager.AddDataBlock(dialog.DBNumber, dialog.DBSize, dialog.DBName, dialog.DBComment))
                    {
                        RefreshDataBlocksList();
                    }
                }
            }
        }

        private void btnRemoveDataBlock_Click(object sender, EventArgs e)
        {
            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        if (MessageBox.Show($"Are you sure you want to remove {selectedText}?", 
                                          "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            plcManager.RemoveDataBlock(dbNumber);
                            RefreshDataBlocksList();
                            RefreshVariablesList();
                        }
                    }
                }
            }
        }

        private void lstDataBlocks_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshVariablesList();
            UpdateDbSimulationButton();
        }

        private void btnAddVariable_Click(object sender, EventArgs e)
        {
            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            // Use bit-aware dialog with full bit addressing support
                            using (var dialog = new BitAwareAddVariableDialog(dataBlock))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK)
                                {
                                    if (plcManager.AddVariableToDataBlock(dbNumber, dialog.VarName, 
                                        dialog.VarType, dialog.VarOffset, dialog.VarComment, dialog.VarBitOffset))
                                    {
                                        RefreshVariablesList();
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a data block first.", "No Data Block Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnGroupAddVariable_Click(object sender, EventArgs e)
        {
            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            // Use group add dialog for adding multiple variables
                            using (var dialog = new GroupAddVariableDialog(dataBlock))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK)
                                {
                                    // Add all variables from the group
                                    int successCount = 0;
                                    int failCount = 0;
                                    
                                    foreach (var varSpec in dialog.Variables)
                                    {
                                        if (plcManager.AddVariableToDataBlock(dbNumber, varSpec.Name, 
                                            varSpec.DataType, varSpec.Offset, varSpec.Comment, varSpec.BitOffset))
                                        {
                                            successCount++;
                                        }
                                        else
                                        {
                                            failCount++;
                                        }
                                    }
                                    
                                    RefreshVariablesList();
                                    
                                    // Show result summary
                                    if (failCount == 0)
                                    {
                                        MessageBox.Show($"Successfully added {successCount} variables.", 
                                                      "Group Add Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                    }
                                    else
                                    {
                                        MessageBox.Show($"Added {successCount} variables successfully.\n{failCount} variables failed to add.", 
                                                      "Group Add Complete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a data block first.", "No Data Block Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>"Set Value..." (F013): start value or a typed value for every selected variable.</summary>
        private void btnUpdateValue_Click(object sender, EventArgs e)
        {
            OpenSetValueDialog();
        }

        private void OpenSetValueDialog()
        {
            if (!TryGetSelectedVariables(out int dbNumber, out var variables))
            {
                MessageBox.Show("Select one or more variables first (Ctrl+A selects all).", "No Variable Selected",
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dialog = new SetValueDialog(variables, dbNumber);
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            ApplyValues(dbNumber, variables, dialog.UseStartValue ? null : dialog.TypedValue);
        }

        /// <summary>Right-click "Reset to start value": no dialog.</summary>
        private void ResetSelectedToStartValue()
        {
            if (TryGetSelectedVariables(out int dbNumber, out var variables))
                ApplyValues(dbNumber, variables, null);
        }

        private void ApplyValues(int dbNumber, IReadOnlyList<PLCVariable> variables, string? typedValue)
        {
            var names = variables.Select(v => v.Name).ToList();
            if (plcManager.SetVariableValues(dbNumber, names, typedValue) > 0)
            {
                RefreshVariableValues(); // in place, so the selection is kept for repeated resets
            }
        }

        private bool TryGetSelectedVariables(out int dbNumber, out IReadOnlyList<PLCVariable> variables)
        {
            variables = lstVariables.SelectedItems.Cast<ListViewItem>()
                .Select(item => item.Tag as PLCVariable)
                .Where(v => v != null)
                .Cast<PLCVariable>()
                .ToList();
            return TryGetSelectedDbNumber(out dbNumber) && variables.Count > 0;
        }

        private void SetUpVariablesContextMenu()
        {
            var menu = new ContextMenuStrip();
            var reset = new ToolStripMenuItem("Reset to start value", null, (s, e) => ResetSelectedToStartValue());
            var setValue = new ToolStripMenuItem("Set value...", null, (s, e) => OpenSetValueDialog());
            var selectAll = new ToolStripMenuItem("Select all", null, (s, e) => SelectAllVariables())
            {
                ShortcutKeyDisplayString = "Ctrl+A"
            };
            menu.Items.AddRange(new ToolStripItem[] { reset, setValue, new ToolStripSeparator(), selectAll });
            menu.Opening += (s, e) =>
            {
                bool hasSelection = lstVariables.SelectedItems.Count > 0;
                reset.Enabled = hasSelection;
                setValue.Enabled = hasSelection;
                selectAll.Enabled = lstVariables.Items.Count > 0;
            };
            lstVariables.ContextMenuStrip = menu;

            lstVariables.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A)
                {
                    SelectAllVariables();
                    e.SuppressKeyPress = true;
                }
            };
        }

        private void SelectAllVariables()
        {
            lstVariables.BeginUpdate();
            foreach (ListViewItem item in lstVariables.Items)
                item.Selected = true;
            lstVariables.EndUpdate();
        }

        private void RefreshDataBlocksList()
        {
            // Keep the selected data block selected across the refresh
            bool hadSelection = TryGetSelectedDbNumber(out int selectedDb);

            lstDataBlocks.Items.Clear();
            foreach (var dataBlock in plcManager.DataBlocks.Values)
            {
                string status = dataBlock.IsRegistered ? "✓" : "✗";
                string sim = dataBlock.HasSimulatedVariables
                    ? (dataBlock.SimulationEnabled ? "  Sim: ON" : "  Sim: OFF")
                    : "";
                int index = lstDataBlocks.Items.Add($"DB{dataBlock.Number} - {dataBlock.Name} [{dataBlock.Size} bytes] {status}{sim}");

                if (hadSelection && dataBlock.Number == selectedDb)
                {
                    lstDataBlocks.SelectedIndex = index;
                }
            }

            UpdateDbSimulationButton();
        }

        private bool TryGetSelectedDbNumber(out int dbNumber)
        {
            dbNumber = 0;
            string selectedText = lstDataBlocks.SelectedItem?.ToString() ?? "";
            return selectedText.StartsWith("DB") &&
                   int.TryParse(selectedText.Split(' ')[0].Substring(2), out dbNumber);
        }

        private void UpdateDbSimulationButton()
        {
            var dataBlock = TryGetSelectedDbNumber(out int dbNumber) ? plcManager.GetDataBlock(dbNumber) : null;
            btnDbSimulation.Enabled = dataBlock != null;
            bool simulating = dataBlock?.IsSimulating == true;
            string text = simulating ? "Stop DB Sim" : "Start DB Sim";
            if (btnDbSimulation.Text != text)
            {
                btnDbSimulation.Text = text;
                ButtonStyler.SetNormal(btnDbSimulation, simulating ? Glyphs.Stop : Glyphs.Start, Palette.Blue);
            }
        }

        private void btnDbSimulation_Click(object sender, EventArgs e)
        {
            if (!TryGetSelectedDbNumber(out int dbNumber) || plcManager.GetDataBlock(dbNumber) is not PLCDataBlock dataBlock)
            {
                MessageBox.Show("Please select a data block first.", "No Data Block Selected",
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (dataBlock.IsSimulating)
            {
                plcManager.StopDataBlockSimulation(dbNumber);
            }
            else
            {
                var unsimulated = plcManager.GetUnsimulatedVariables(dbNumber);
                if (unsimulated.Count > 0)
                {
                    var defaults = unsimulated
                        .GroupBy(v => v.DataType)
                        .Select(g => $"  • {g.Count()} × {g.Key}: {VariableSimulation.DefaultFor(g.Key).Describe(g.Key)}");

                    string message =
                        $"Start simulation for all variables in DB{dbNumber}?\n\n" +
                        $"{unsimulated.Count} variable(s) have no simulation yet and will get these defaults:\n" +
                        string.Join("\n", defaults) + "\n\n" +
                        "Variables that already have a simulation keep their settings. " +
                        "You can fine-tune any variable afterwards with Simulation...";

                    if (MessageBox.Show(message, "Start DB Simulation",
                                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        return;
                    }
                }

                plcManager.StartDataBlockSimulation(dbNumber);
            }

            RefreshDataBlocksList(); // also refreshes the variables list via the re-selection
        }

        private void RefreshVariablesList()
        {
            lstVariables.Items.Clear();
            UpdateDbSimulationButton(); // a variable edit/delete can change whether the DB is simulating

            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            foreach (var variable in dataBlock.Variables)
                            {
                                var item = new ListViewItem(variable.Name)
                                {
                                    Tag = variable,
                                    ImageKey = variable.Simulation.IsActive ? "sim" : "static"
                                };
                                item.SubItems.Add(variable.DataType);
                                item.SubItems.Add(ValueFormatter.Address(variable)); // S7 notation: DBX8.0, DBW10, DBD0
                                item.SubItems.Add(ValueFormatter.Value(variable));
                                item.SubItems.Add(variable.Comment);
                                string sim = variable.Simulation.Describe(variable.DataType);
                                if (sim.Length > 0 && !dataBlock.SimulationEnabled)
                                {
                                    sim += " (DB sim stopped)";
                                }
                                item.SubItems.Add(sim);
                                lstVariables.Items.Add(item);
                            }
                        }
                    }
                }
            }

            FitCommentColumn(); // a vertical scrollbar may have appeared or gone
        }

        private void UpdateUIForPLCState()
        {
            // Update UI buttons and status to reflect current PLC state
            ApplyPlcState(plcManager.IsRunning);
        }

        private void timerStatus_Tick(object sender, EventArgs e)
        {
            if (closing) return;

            // A failure here would repeat twice a second: log each distinct error once instead of
            // sending every tick to the global error dialog.
            try
            {
                DrainStatusMessages();
                UpdateStatusStrip();

                if (plcManager.IsSimulationRunning)
                {
                    RefreshVariableValues();
                }
                lastTimerError = null;
            }
            catch (Exception ex)
            {
                if (ex.Message != lastTimerError)
                {
                    lastTimerError = ex.Message;
                    uiLog.LogError(ex, "Status refresh failed");
                }
            }
        }

        /// <summary>
        /// Updates only the Value column in place, so simulated values tick live
        /// without losing the selection or flickering the list.
        /// </summary>
        private void RefreshVariableValues()
        {
            foreach (ListViewItem item in lstVariables.Items)
            {
                if (item.Tag is PLCVariable variable && item.SubItems.Count > 3)
                {
                    string text = ValueFormatter.Value(variable);
                    if (item.SubItems[3].Text != text)
                    {
                        item.SubItems[3].Text = text;
                    }
                }
            }
        }

        private void btnSimulation_Click(object sender, EventArgs e)
        {
            if (lstVariables.SelectedItems.Count == 0 || lstDataBlocks.SelectedItem == null)
            {
                MessageBox.Show("Please select one or more variables to simulate.", "No Variable Selected",
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TryGetSelectedDbNumber(out int dbNumber))
            {
                return;
            }

            var variables = lstVariables.SelectedItems.Cast<ListViewItem>()
                .Select(item => item.Tag as PLCVariable)
                .OfType<PLCVariable>()
                .ToList();
            if (variables.Count == 0)
            {
                return;
            }

            if (variables.Select(v => v.DataType).Distinct().Count() > 1)
            {
                MessageBox.Show("All selected variables must have the same data type to share a simulation.",
                              "Mixed Data Types", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!SimulationTypes.IsSupported(variables[0].DataType))
            {
                MessageBox.Show($"{variables[0].DataType} variables cannot be simulated.",
                              "Not Supported", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new SimulationConfigDialog(variables, dbNumber))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    if (plcManager.SetVariableSimulation(dbNumber, variables.Select(v => v.Name), dialog.Result) > 0)
                    {
                        RefreshDataBlocksList(); // updates the DB's Sim tag and the variables list
                    }
                }
            }
        }

        private void btnEditDataBlock_Click(object sender, EventArgs e)
        {
            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            using (var dialog = new EditDataBlockDialog(dbNumber, dataBlock.Name, dataBlock.Size, dataBlock.Comment))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK)
                                {
                                    if (plcManager.UpdateDataBlock(dbNumber, dialog.DBName, dialog.DBSize, dialog.DBComment))
                                    {
                                        RefreshDataBlocksList();
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a data block to edit.", "No Data Block Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnCopyDataBlock_Click(object sender, EventArgs e)
        {
            if (lstDataBlocks.SelectedItem != null)
            {
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            using (var dialog = new CopyDataBlockDialog(dbNumber, dataBlock.Name))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK)
                                {
                                    if (plcManager.CopyDataBlock(dbNumber, dialog.TargetDBNumber, dialog.NewDBName))
                                    {
                                        RefreshDataBlocksList();
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a data block to copy.", "No Data Block Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnEditVariable_Click(object sender, EventArgs e)
        {
            if (lstVariables.SelectedItems.Count > 0 && lstDataBlocks.SelectedItem != null)
            {
                var selectedVar = lstVariables.SelectedItems[0];
                if (selectedVar.Tag is not PLCVariable selected)
                    return;

                // From the variable itself: the Address column shows S7 notation (F014), not a plain offset.
                string varName = selected.Name;
                string varType = selected.DataType;
                int varOffset = selected.Offset;
                string varComment = selected.Comment;
                
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        var dataBlock = plcManager.GetDataBlock(dbNumber);
                        if (dataBlock != null)
                        {
                            // Find the actual variable to get bit offset
                            var variable = dataBlock.Variables.Find(v => v.Name == varName);
                            int bitOffset = variable?.BitOffset ?? 0;
                            
                            // Use bit-aware dialog with full bit addressing support
                            using (var dialog = new BitAwareEditVariableDialog(dataBlock, varName, varType, varOffset, varComment, bitOffset))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK)
                                {
                                    if (plcManager.UpdateVariable(dbNumber, varName, dialog.VarName, dialog.VarType, dialog.VarOffset, dialog.VarComment, dialog.VarBitOffset))
                                    {
                                        RefreshVariablesList();
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a variable to edit.", "No Variable Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDeleteVariable_Click(object sender, EventArgs e)
        {
            if (lstVariables.SelectedItems.Count > 0 && lstDataBlocks.SelectedItem != null)
            {
                var selectedVar = lstVariables.SelectedItems[0];
                string varName = selectedVar.Text;
                
                string selectedText = lstDataBlocks.SelectedItem.ToString() ?? "";
                if (selectedText.StartsWith("DB"))
                {
                    string dbNumberStr = selectedText.Split(' ')[0].Substring(2);
                    if (int.TryParse(dbNumberStr, out int dbNumber))
                    {
                        if (MessageBox.Show($"Are you sure you want to delete variable '{varName}'?", 
                                          "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            if (plcManager.DeleteVariable(dbNumber, varName))
                            {
                                RefreshVariablesList();
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("Please select a variable to delete.", "No Variable Selected", 
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnNetworkConfig_Click(object sender, EventArgs e)
        {
            var (port, autoStart, serverName, bindAddress, rack, slot) = plcManager.GetConfiguration();
            
            using (var dialog = new NetworkConfigDialog(port, bindAddress, rack, slot, autoStart, serverName))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    plcManager.SetNetworkConfiguration(dialog.Port, dialog.BindAddress, dialog.Rack, dialog.Slot, dialog.AutoStart, dialog.ServerName);
                    
                    // Show restart message if server is running
                    if (plcManager.IsRunning)
                    {
                        MessageBox.Show("Network configuration updated. Please restart the PLC server for changes to take effect.", 
                                      "Configuration Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Stop UI producers first, then shut the PLC down. Messages raised during shutdown
            // still reach the log file; they are no longer shown.
            closing = true;
            SaveWindowLayout();
            timerStatus.Stop();
            plcManager.StatusReported -= PLCManager_StatusReported;
            plcManager.DataBlocksChanged -= PLCManager_DataBlocksChanged;
            healthMonitor.Dispose();
            plcManager?.Dispose();
        }
    }
}
