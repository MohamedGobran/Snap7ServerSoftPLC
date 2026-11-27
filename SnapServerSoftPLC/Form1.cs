using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Extensions.Logging;
using SnapServerSoftPLC.Diagnostics;

namespace SnapServerSoftPLC
{
    public partial class Form1 : Form
    {
        private const int MaxLogLines = 1000;
        private const int LogRebuildSlack = 200;
        private const int MaxMessagesPerDrain = 500;

        private PLCManager plcManager;
        private readonly HealthMonitor healthMonitor;
        private readonly ILogger uiLog = AppLog.CreateLogger("UI");
        private readonly int uiThreadId = Environment.CurrentManagedThreadId;

        // Status messages arrive from any thread (UI, snap7 native threads, timers). They are only
        // queued there and shown by the UI thread, so no producer ever waits for the UI (F001 S2).
        private readonly ConcurrentQueue<(DateTime Time, string Message)> pendingStatus = new();
        private readonly Queue<string> logLines = new();
        private int textBoxLineCount;
        private volatile bool closing;
        private string? lastTimerError;

        // Smallest useful pane sizes (F012). Set here, not in the designer: SplitContainer can throw
        // when minimum sizes are applied before the control has its final size.
        private const int DataBlocksPaneMin = 200, VariablesPaneMin = 300, DataAreaMin = 150, LogPaneMin = 50;
        private const int CommentColumnMin = 120;
        private readonly WindowLayout? savedLayout;

        public Form1()
        {
            InitializeComponent();
            txtLog.MaxLength = 0; // no edit-control limit; the length is bounded by MaxLogLines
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
            plcManager.StatusChanged += PLCManager_StatusChanged;
            plcManager.DataBlocksChanged += PLCManager_DataBlocksChanged;
            healthMonitor = new HealthMonitor(AppLog.CreateLogger("Health"), plcManager.GetHealthSummary, TimeSpan.FromSeconds(60));

            RefreshDataBlocksList();
            timerStatus.Start();

            // Update UI to reflect current PLC state (in case it auto-started)
            UpdateUIForPLCState();
        }

        private void PLCManager_StatusChanged(object? sender, string message)
        {
            pendingStatus.Enqueue((DateTime.Now, message));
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

        private void LogMessage(string message)
        {
            PLCManager_StatusChanged(this, message);
        }

        /// <summary>Shows queued status messages: one AppendText per batch, at most ~1,000 lines kept.</summary>
        private void DrainStatusMessages()
        {
            if (pendingStatus.IsEmpty) return;

            var batch = new StringBuilder();
            string? last = null;
            int count = 0;
            while (count < MaxMessagesPerDrain && pendingStatus.TryDequeue(out var item))
            {
                string line = $"[{item.Time:HH:mm:ss}] {item.Message}";
                logLines.Enqueue(line);
                batch.Append(line).Append("\r\n");
                last = item.Message;
                count++;
            }
            while (logLines.Count > MaxLogLines)
                logLines.Dequeue();

            textBoxLineCount += count;
            if (textBoxLineCount > MaxLogLines + LogRebuildSlack)
            {
                txtLog.Text = string.Join("\r\n", logLines) + "\r\n";
                textBoxLineCount = logLines.Count;
                txtLog.SelectionStart = txtLog.TextLength;
                txtLog.ScrollToCaret();
            }
            else
            {
                txtLog.AppendText(batch.ToString()); // also scrolls to the end
            }

            if (last != null)
                statusLabel.Text = last;
        }

        private void SetUpLogContextMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open log folder", null, (s, e) => AppPaths.OpenLogFolder());
            menu.Items.Add("Copy", null, (s, e) =>
            {
                string text = txtLog.SelectionLength > 0 ? txtLog.SelectedText : txtLog.Text;
                if (!string.IsNullOrEmpty(text))
                    Clipboard.SetText(text);
            });
            menu.Items.Add("Clear view", null, (s, e) =>
            {
                logLines.Clear();
                textBoxLineCount = 0;
                txtLog.Clear();
            });
            txtLog.ContextMenuStrip = menu;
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
            statusLogFolder.Text = "⚠ Previous session ended unexpectedly - open log folder";
            statusLogFolder.ForeColor = System.Drawing.Color.DarkOrange;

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
            if (savedLayout == null) return;

            if (savedLayout.IsOnScreen())
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = savedLayout.Bounds; // MinimumSize still applies
            }
            if (savedLayout.Maximized)
                WindowState = FormWindowState.Maximized;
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
            if (plcManager.StartPLC())
            {
                btnStartPLC.Enabled = false;
                btnStopPLC.Enabled = true;
                lblStatus.Text = "Running";
                lblStatus.ForeColor = System.Drawing.Color.Green;
            }
        }

        private void btnStopPLC_Click(object sender, EventArgs e)
        {
            if (plcManager.StopPLC())
            {
                btnStartPLC.Enabled = true;
                btnStopPLC.Enabled = false;
                lblStatus.Text = "Stopped";
                lblStatus.ForeColor = System.Drawing.Color.Red;
            }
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
            btnDbSimulation.Text = dataBlock?.IsSimulating == true ? "Stop DB Sim" : "Start DB Sim";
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
                                var item = new ListViewItem(variable.Name) { Tag = variable };
                                item.SubItems.Add(variable.DataType);
                                item.SubItems.Add(variable.FullAddress); // Shows bit addressing for BOOL variables
                                item.SubItems.Add(variable.Value?.ToString() ?? "");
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
            if (plcManager.IsRunning)
            {
                btnStartPLC.Enabled = false;
                btnStopPLC.Enabled = true;
                lblStatus.Text = "Running";
                lblStatus.ForeColor = System.Drawing.Color.Green;
            }
            else
            {
                btnStartPLC.Enabled = true;
                btnStopPLC.Enabled = false;
                lblStatus.Text = "Stopped";
                lblStatus.ForeColor = System.Drawing.Color.Red;
            }
        }

        private void timerStatus_Tick(object sender, EventArgs e)
        {
            if (closing) return;

            // A failure here would repeat twice a second: log each distinct error once instead of
            // sending every tick to the global error dialog.
            try
            {
                DrainStatusMessages();

                var status = plcManager.GetServerStatus();

                lblServerStatus.Text = status.IsRunning ? "Server: Running" : "Server: Stopped";
                lblClients.Text = $"Clients: {status.ClientsCount}";

                if (status.IsRunning && status.ClientsCount > 0)
                {
                    lblClients.ForeColor = System.Drawing.Color.Green;
                }
                else
                {
                    lblClients.ForeColor = System.Drawing.Color.Black;
                }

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
                    string text = variable.Value?.ToString() ?? "";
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
                string varName = selectedVar.Text;
                string varType = selectedVar.SubItems[1].Text;
                string address = selectedVar.SubItems[2].Text;
                string varComment = selectedVar.SubItems[4].Text;
                
                // Parse address (could be "5" or "5.3" for BOOL)
                int varOffset;
                if (address.Contains("."))
                {
                    var parts = address.Split('.');
                    varOffset = int.Parse(parts[0]);
                }
                else
                {
                    varOffset = int.Parse(address);
                }
                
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
            plcManager.StatusChanged -= PLCManager_StatusChanged;
            plcManager.DataBlocksChanged -= PLCManager_DataBlocksChanged;
            healthMonitor.Dispose();
            plcManager?.Dispose();
        }
    }
}
