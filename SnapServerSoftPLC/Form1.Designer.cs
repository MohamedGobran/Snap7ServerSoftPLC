namespace SnapServerSoftPLC
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            btnStartPLC = new Button();
            btnStopPLC = new Button();
            btnNetworkConfig = new Button();
            lblStatus = new Label();
            btnEditDataBlock = new Button();
            btnCopyDataBlock = new Button();
            btnEditVariable = new Button();
            btnDeleteVariable = new Button();
            btnSimulation = new Button();
            btnDbSimulation = new Button();
            panelStatus = new TableLayoutPanel();
            lblSimulation = new Label();
            lblClients = new Label();
            lblServerStatus = new Label();
            grpDataBlocks = new GroupBox();
            flowDataBlockButtons = new FlowLayoutPanel();
            btnRemoveDataBlock = new Button();
            btnAddDataBlock = new Button();
            lstDataBlocks = new ListBox();
            grpVariables = new GroupBox();
            flowVariableButtons = new FlowLayoutPanel();
            btnUpdateValue = new Button();
            btnGroupAddVariable = new Button();
            btnAddVariable = new Button();
            lstVariables = new ListView();
            colVarName = new ColumnHeader();
            colVarType = new ColumnHeader();
            colVarOffset = new ColumnHeader();
            colVarValue = new ColumnHeader();
            colVarComment = new ColumnHeader();
            colVarSimulation = new ColumnHeader();
            lstLog = new ListBox();
            grpLog = new GroupBox();
            statusStrip = new StatusStrip();
            statusLabel = new ToolStripStatusLabel();
            statusLogFolder = new ToolStripStatusLabel();
            timerStatus = new System.Windows.Forms.Timer(components);
            panelHeader = new Panel();
            splitMain = new SplitContainer();
            splitData = new SplitContainer();
            panelStatus.SuspendLayout();
            grpDataBlocks.SuspendLayout();
            flowDataBlockButtons.SuspendLayout();
            grpVariables.SuspendLayout();
            flowVariableButtons.SuspendLayout();
            grpLog.SuspendLayout();
            statusStrip.SuspendLayout();
            panelHeader.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitMain).BeginInit();
            splitMain.Panel1.SuspendLayout();
            splitMain.Panel2.SuspendLayout();
            splitMain.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitData).BeginInit();
            splitData.Panel1.SuspendLayout();
            splitData.Panel2.SuspendLayout();
            splitData.SuspendLayout();
            SuspendLayout();
            //
            // btnStartPLC
            //
            // Colours, fonts and icons of all buttons are applied in Form1.ApplyVisualStyle (F014).
            btnStartPLC.Location = new Point(14, 14);
            btnStartPLC.Margin = new Padding(4, 3, 4, 3);
            btnStartPLC.Name = "btnStartPLC";
            btnStartPLC.Size = new Size(117, 40);
            btnStartPLC.TabIndex = 0;
            btnStartPLC.Text = "Start PLC";
            btnStartPLC.UseVisualStyleBackColor = true;
            btnStartPLC.Click += btnStartPLC_Click;
            //
            // btnStopPLC
            //
            btnStopPLC.Enabled = false;
            btnStopPLC.Location = new Point(138, 14);
            btnStopPLC.Margin = new Padding(4, 3, 4, 3);
            btnStopPLC.Name = "btnStopPLC";
            btnStopPLC.Size = new Size(117, 40);
            btnStopPLC.TabIndex = 1;
            btnStopPLC.Text = "Stop PLC";
            btnStopPLC.UseVisualStyleBackColor = true;
            btnStopPLC.Click += btnStopPLC_Click;
            //
            // btnNetworkConfig
            //
            btnNetworkConfig.Location = new Point(262, 14);
            btnNetworkConfig.Margin = new Padding(4, 3, 4, 3);
            btnNetworkConfig.Name = "btnNetworkConfig";
            btnNetworkConfig.Size = new Size(140, 40);
            btnNetworkConfig.TabIndex = 2;
            btnNetworkConfig.Text = "Network Config";
            btnNetworkConfig.UseVisualStyleBackColor = true;
            btnNetworkConfig.Click += btnNetworkConfig_Click;
            //
            // lblStatus
            //
            lblStatus.Anchor = AnchorStyles.Left;
            lblStatus.AutoSize = true;
            lblStatus.Font = new Font("Segoe UI Semibold", 10F);
            lblStatus.Margin = new Padding(0, 0, 18, 0);
            lblStatus.Name = "lblStatus";
            lblStatus.TabIndex = 0;
            lblStatus.Text = "Stopped";
            //
            // lblServerStatus
            //
            lblServerStatus.Anchor = AnchorStyles.Left;
            lblServerStatus.AutoSize = true;
            lblServerStatus.Margin = new Padding(0, 0, 18, 0);
            lblServerStatus.Name = "lblServerStatus";
            lblServerStatus.TabIndex = 1;
            lblServerStatus.Text = "0.0.0.0 : 102";
            //
            // lblClients
            //
            lblClients.Anchor = AnchorStyles.Left;
            lblClients.AutoSize = true;
            lblClients.Margin = new Padding(0, 0, 18, 0);
            lblClients.Name = "lblClients";
            lblClients.TabIndex = 2;
            lblClients.Text = "0 clients";
            //
            // lblSimulation
            //
            lblSimulation.Anchor = AnchorStyles.Left;
            lblSimulation.AutoSize = true;
            lblSimulation.Margin = new Padding(0);
            lblSimulation.Name = "lblSimulation";
            lblSimulation.TabIndex = 3;
            lblSimulation.Text = "Simulation off";
            //
            // panelStatus (status strip: beside the buttons, or below them on narrow windows)
            //
            panelStatus.BackColor = Color.White;
            panelStatus.ColumnCount = 5;
            panelStatus.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelStatus.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelStatus.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelStatus.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panelStatus.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panelStatus.Controls.Add(lblStatus, 0, 0);
            panelStatus.Controls.Add(lblServerStatus, 1, 0);
            panelStatus.Controls.Add(lblClients, 2, 0);
            panelStatus.Controls.Add(lblSimulation, 3, 0);
            panelStatus.Location = new Point(414, 14);
            panelStatus.Name = "panelStatus";
            panelStatus.Padding = new Padding(10, 0, 10, 0);
            panelStatus.RowCount = 1;
            panelStatus.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelStatus.Size = new Size(1012, 40);
            panelStatus.TabIndex = 3;
            //
            // panelHeader
            //
            panelHeader.Controls.Add(btnStartPLC);
            panelHeader.Controls.Add(btnStopPLC);
            panelHeader.Controls.Add(btnNetworkConfig);
            panelHeader.Controls.Add(panelStatus);
            panelHeader.Dock = DockStyle.Top;
            panelHeader.Location = new Point(0, 0);
            panelHeader.Name = "panelHeader";
            panelHeader.Size = new Size(1440, 68);
            panelHeader.TabIndex = 0;
            //
            // btnAddDataBlock
            //
            btnAddDataBlock.Margin = new Padding(3);
            btnAddDataBlock.Name = "btnAddDataBlock";
            btnAddDataBlock.Size = new Size(88, 27);
            btnAddDataBlock.TabIndex = 0;
            btnAddDataBlock.Text = "Add DB";
            btnAddDataBlock.UseVisualStyleBackColor = true;
            btnAddDataBlock.Click += btnAddDataBlock_Click;
            //
            // btnRemoveDataBlock
            //
            btnRemoveDataBlock.Margin = new Padding(3);
            btnRemoveDataBlock.Name = "btnRemoveDataBlock";
            btnRemoveDataBlock.Size = new Size(88, 27);
            btnRemoveDataBlock.TabIndex = 1;
            btnRemoveDataBlock.Text = "Remove DB";
            btnRemoveDataBlock.UseVisualStyleBackColor = true;
            btnRemoveDataBlock.Click += btnRemoveDataBlock_Click;
            //
            // btnEditDataBlock
            //
            btnEditDataBlock.Margin = new Padding(3);
            btnEditDataBlock.Name = "btnEditDataBlock";
            btnEditDataBlock.Size = new Size(88, 27);
            btnEditDataBlock.TabIndex = 2;
            btnEditDataBlock.Text = "Edit DB";
            btnEditDataBlock.UseVisualStyleBackColor = true;
            btnEditDataBlock.Click += btnEditDataBlock_Click;
            //
            // btnCopyDataBlock
            //
            btnCopyDataBlock.Margin = new Padding(3);
            btnCopyDataBlock.Name = "btnCopyDataBlock";
            btnCopyDataBlock.Size = new Size(88, 27);
            btnCopyDataBlock.TabIndex = 3;
            btnCopyDataBlock.Text = "Copy DB";
            btnCopyDataBlock.UseVisualStyleBackColor = true;
            btnCopyDataBlock.Click += btnCopyDataBlock_Click;
            //
            // btnDbSimulation
            //
            btnDbSimulation.Enabled = false;
            btnDbSimulation.Margin = new Padding(3);
            btnDbSimulation.Name = "btnDbSimulation";
            btnDbSimulation.Size = new Size(120, 27);
            btnDbSimulation.TabIndex = 4;
            btnDbSimulation.Text = "Start DB Sim";
            btnDbSimulation.UseVisualStyleBackColor = true;
            btnDbSimulation.Click += btnDbSimulation_Click;
            //
            // flowDataBlockButtons
            //
            flowDataBlockButtons.AutoSize = true;
            flowDataBlockButtons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flowDataBlockButtons.Controls.Add(btnAddDataBlock);
            flowDataBlockButtons.Controls.Add(btnRemoveDataBlock);
            flowDataBlockButtons.Controls.Add(btnEditDataBlock);
            flowDataBlockButtons.Controls.Add(btnCopyDataBlock);
            flowDataBlockButtons.Controls.Add(btnDbSimulation);
            flowDataBlockButtons.Dock = DockStyle.Bottom;
            flowDataBlockButtons.Name = "flowDataBlockButtons";
            flowDataBlockButtons.Padding = new Padding(0, 3, 0, 0);
            flowDataBlockButtons.TabIndex = 1;
            //
            // lstDataBlocks
            //
            lstDataBlocks.Dock = DockStyle.Fill;
            lstDataBlocks.DrawMode = DrawMode.OwnerDrawFixed;
            lstDataBlocks.FormattingEnabled = true;
            lstDataBlocks.IntegralHeight = false;
            lstDataBlocks.ItemHeight = 26;
            lstDataBlocks.Margin = new Padding(4, 3, 4, 3);
            lstDataBlocks.Name = "lstDataBlocks";
            lstDataBlocks.TabIndex = 0;
            lstDataBlocks.SelectedIndexChanged += lstDataBlocks_SelectedIndexChanged;
            //
            // grpDataBlocks
            //
            grpDataBlocks.Controls.Add(lstDataBlocks);
            grpDataBlocks.Controls.Add(flowDataBlockButtons);
            grpDataBlocks.Dock = DockStyle.Fill;
            grpDataBlocks.Margin = new Padding(4, 3, 4, 3);
            grpDataBlocks.Name = "grpDataBlocks";
            grpDataBlocks.Padding = new Padding(4, 3, 4, 3);
            grpDataBlocks.TabIndex = 0;
            grpDataBlocks.TabStop = false;
            grpDataBlocks.Text = "Data Blocks";
            //
            // btnAddVariable
            //
            btnAddVariable.Margin = new Padding(3);
            btnAddVariable.Name = "btnAddVariable";
            btnAddVariable.Size = new Size(88, 27);
            btnAddVariable.TabIndex = 0;
            btnAddVariable.Text = "Add Variable";
            btnAddVariable.UseVisualStyleBackColor = true;
            btnAddVariable.Click += btnAddVariable_Click;
            //
            // btnGroupAddVariable
            //
            btnGroupAddVariable.Margin = new Padding(3);
            btnGroupAddVariable.Name = "btnGroupAddVariable";
            btnGroupAddVariable.Size = new Size(88, 27);
            btnGroupAddVariable.TabIndex = 1;
            btnGroupAddVariable.Text = "Add Group";
            btnGroupAddVariable.UseVisualStyleBackColor = true;
            btnGroupAddVariable.Click += btnGroupAddVariable_Click;
            //
            // btnUpdateValue
            //
            btnUpdateValue.Margin = new Padding(3);
            btnUpdateValue.Name = "btnUpdateValue";
            btnUpdateValue.Size = new Size(99, 27);
            btnUpdateValue.TabIndex = 2;
            btnUpdateValue.Text = "Set Value...";
            btnUpdateValue.UseVisualStyleBackColor = true;
            btnUpdateValue.Click += btnUpdateValue_Click;
            //
            // btnEditVariable
            //
            btnEditVariable.Margin = new Padding(3);
            btnEditVariable.Name = "btnEditVariable";
            btnEditVariable.Size = new Size(88, 27);
            btnEditVariable.TabIndex = 3;
            btnEditVariable.Text = "Edit Variable";
            btnEditVariable.UseVisualStyleBackColor = true;
            btnEditVariable.Click += btnEditVariable_Click;
            //
            // btnDeleteVariable
            //
            btnDeleteVariable.Margin = new Padding(3);
            btnDeleteVariable.Name = "btnDeleteVariable";
            btnDeleteVariable.Size = new Size(88, 27);
            btnDeleteVariable.TabIndex = 4;
            btnDeleteVariable.Text = "Delete Variable";
            btnDeleteVariable.UseVisualStyleBackColor = true;
            btnDeleteVariable.Click += btnDeleteVariable_Click;
            //
            // btnSimulation
            //
            btnSimulation.Margin = new Padding(3);
            btnSimulation.Name = "btnSimulation";
            btnSimulation.Size = new Size(99, 27);
            btnSimulation.TabIndex = 5;
            btnSimulation.Text = "Simulation...";
            btnSimulation.UseVisualStyleBackColor = true;
            btnSimulation.Click += btnSimulation_Click;
            //
            // flowVariableButtons
            //
            flowVariableButtons.AutoSize = true;
            flowVariableButtons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flowVariableButtons.Controls.Add(btnAddVariable);
            flowVariableButtons.Controls.Add(btnGroupAddVariable);
            flowVariableButtons.Controls.Add(btnUpdateValue);
            flowVariableButtons.Controls.Add(btnEditVariable);
            flowVariableButtons.Controls.Add(btnDeleteVariable);
            flowVariableButtons.Controls.Add(btnSimulation);
            flowVariableButtons.Dock = DockStyle.Bottom;
            flowVariableButtons.Name = "flowVariableButtons";
            flowVariableButtons.Padding = new Padding(0, 3, 0, 0);
            flowVariableButtons.TabIndex = 1;
            //
            // lstVariables
            //
            lstVariables.Columns.AddRange(new ColumnHeader[] { colVarName, colVarType, colVarOffset, colVarValue, colVarComment, colVarSimulation });
            lstVariables.Dock = DockStyle.Fill;
            lstVariables.FullRowSelect = true;
            lstVariables.GridLines = true;
            lstVariables.Margin = new Padding(4, 3, 4, 3);
            lstVariables.Name = "lstVariables";
            lstVariables.TabIndex = 0;
            lstVariables.UseCompatibleStateImageBehavior = false;
            lstVariables.View = View.Details;
            //
            // colVarName
            //
            colVarName.Text = "Name";
            colVarName.Width = 100;
            //
            // colVarType
            //
            colVarType.Text = "Type";
            //
            // colVarOffset
            //
            colVarOffset.Text = "Address";
            colVarOffset.Width = 70;
            //
            // colVarValue
            //
            colVarValue.Text = "Value";
            colVarValue.Width = 80;
            //
            // colVarComment
            //
            colVarComment.Text = "Comment";
            colVarComment.Width = 120;
            //
            // colVarSimulation
            //
            colVarSimulation.Text = "Simulation";
            colVarSimulation.Width = 160;
            //
            // grpVariables
            //
            grpVariables.Controls.Add(lstVariables);
            grpVariables.Controls.Add(flowVariableButtons);
            grpVariables.Dock = DockStyle.Fill;
            grpVariables.Margin = new Padding(4, 3, 4, 3);
            grpVariables.Name = "grpVariables";
            grpVariables.Padding = new Padding(4, 3, 4, 3);
            grpVariables.TabIndex = 0;
            grpVariables.TabStop = false;
            grpVariables.Text = "Variables";
            //
            // splitData
            //
            splitData.Dock = DockStyle.Fill;
            splitData.Location = new Point(10, 0);
            splitData.Name = "splitData";
            //
            // splitData.Panel1
            //
            splitData.Panel1.Controls.Add(grpDataBlocks);
            //
            // splitData.Panel2
            //
            splitData.Panel2.Controls.Add(grpVariables);
            splitData.Size = new Size(1420, 354);
            splitData.SplitterDistance = 571;
            splitData.SplitterWidth = 6;
            splitData.TabIndex = 0;
            //
            // lstLog (one row per message, drawn with a level icon - F014)
            //
            lstLog.Dock = DockStyle.Fill;
            lstLog.DrawMode = DrawMode.OwnerDrawFixed;
            lstLog.FormattingEnabled = true;
            lstLog.IntegralHeight = false;
            lstLog.ItemHeight = 22;
            lstLog.Margin = new Padding(4, 3, 4, 3);
            lstLog.Name = "lstLog";
            lstLog.SelectionMode = SelectionMode.MultiExtended;
            lstLog.TabIndex = 0;
            //
            // grpLog
            //
            grpLog.Controls.Add(lstLog);
            grpLog.Dock = DockStyle.Fill;
            grpLog.Margin = new Padding(4, 3, 4, 3);
            grpLog.Name = "grpLog";
            grpLog.Padding = new Padding(4, 3, 4, 3);
            grpLog.TabIndex = 0;
            grpLog.TabStop = false;
            grpLog.Text = "Log";
            //
            // splitMain
            //
            splitMain.Dock = DockStyle.Fill;
            splitMain.FixedPanel = FixedPanel.Panel2;
            splitMain.Location = new Point(0, 68);
            splitMain.Name = "splitMain";
            splitMain.Orientation = Orientation.Horizontal;
            //
            // splitMain.Panel1
            //
            splitMain.Panel1.Controls.Add(splitData);
            splitMain.Panel1.Padding = new Padding(10, 0, 10, 0);
            //
            // splitMain.Panel2
            //
            splitMain.Panel2.Controls.Add(grpLog);
            splitMain.Panel2.Padding = new Padding(10, 0, 10, 4);
            splitMain.Size = new Size(1440, 520);
            splitMain.SplitterDistance = 354;
            splitMain.SplitterWidth = 6;
            splitMain.TabIndex = 1;
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { statusLabel, statusLogFolder });
            statusStrip.Location = new Point(0, 588);
            statusStrip.Name = "statusStrip";
            statusStrip.Padding = new Padding(1, 0, 16, 0);
            statusStrip.Size = new Size(1440, 22);
            statusStrip.TabIndex = 2;
            statusStrip.Text = "statusStrip1";
            //
            // statusLabel
            //
            statusLabel.Name = "statusLabel";
            statusLabel.Size = new Size(39, 17);
            statusLabel.Spring = true;
            statusLabel.Text = "Ready";
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            // statusLogFolder
            //
            statusLogFolder.IsLink = true;
            statusLogFolder.Name = "statusLogFolder";
            statusLogFolder.Size = new Size(95, 17);
            statusLogFolder.Text = "Open log folder";
            statusLogFolder.ToolTipText = "Open the folder with the application log files";
            statusLogFolder.Click += statusLogFolder_Click;
            //
            // timerStatus
            //
            timerStatus.Interval = 500;
            timerStatus.Tick += timerStatus_Tick;
            //
            // Form1
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1440, 610); // default arrangement chosen by the owner (F012 change log)
            // Fill first, then the edges: WinForms docks in reverse order, so the
            // header and status bar take their space and splitMain gets the rest.
            Controls.Add(splitMain);
            Controls.Add(panelHeader);
            Controls.Add(statusStrip);
            Margin = new Padding(4, 3, 4, 3);
            MinimumSize = new Size(800, 520);
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Snap7 Soft PLC Server";
            FormClosing += Form1_FormClosing;
            Shown += Form1_Shown;
            panelStatus.ResumeLayout(false);
            panelStatus.PerformLayout();
            flowDataBlockButtons.ResumeLayout(false);
            grpDataBlocks.ResumeLayout(false);
            grpDataBlocks.PerformLayout();
            flowVariableButtons.ResumeLayout(false);
            grpVariables.ResumeLayout(false);
            grpVariables.PerformLayout();
            grpLog.ResumeLayout(false);
            grpLog.PerformLayout();
            splitData.Panel1.ResumeLayout(false);
            splitData.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitData).EndInit();
            splitData.ResumeLayout(false);
            splitMain.Panel1.ResumeLayout(false);
            splitMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitMain).EndInit();
            splitMain.ResumeLayout(false);
            panelHeader.ResumeLayout(false);
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Button btnStartPLC;
        private System.Windows.Forms.Button btnStopPLC;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.TableLayoutPanel panelStatus;
        private System.Windows.Forms.Label lblSimulation;
        private System.Windows.Forms.Label lblClients;
        private System.Windows.Forms.Label lblServerStatus;
        private System.Windows.Forms.GroupBox grpDataBlocks;
        private System.Windows.Forms.Button btnAddDataBlock;
        private System.Windows.Forms.Button btnRemoveDataBlock;
        private System.Windows.Forms.ListBox lstDataBlocks;
        private System.Windows.Forms.GroupBox grpVariables;
        private System.Windows.Forms.Button btnAddVariable;
        private System.Windows.Forms.Button btnGroupAddVariable;
        private System.Windows.Forms.Button btnUpdateValue;
        private System.Windows.Forms.ListView lstVariables;
        private System.Windows.Forms.ColumnHeader colVarName;
        private System.Windows.Forms.ColumnHeader colVarType;
        private System.Windows.Forms.ColumnHeader colVarOffset;
        private System.Windows.Forms.ColumnHeader colVarValue;
        private System.Windows.Forms.ColumnHeader colVarComment;
        private System.Windows.Forms.ListBox lstLog;
        private System.Windows.Forms.GroupBox grpLog;
        private System.Windows.Forms.StatusStrip statusStrip;
        private System.Windows.Forms.ToolStripStatusLabel statusLabel;
        private System.Windows.Forms.ToolStripStatusLabel statusLogFolder;
        private System.Windows.Forms.Timer timerStatus;
        private System.Windows.Forms.Button btnEditDataBlock;
        private System.Windows.Forms.Button btnCopyDataBlock;
        private System.Windows.Forms.Button btnEditVariable;
        private System.Windows.Forms.Button btnDeleteVariable;
        private System.Windows.Forms.Button btnSimulation;
        private System.Windows.Forms.Button btnDbSimulation;
        private System.Windows.Forms.ColumnHeader colVarSimulation;
        private System.Windows.Forms.Button btnNetworkConfig;
        private System.Windows.Forms.Panel panelHeader;
        private System.Windows.Forms.SplitContainer splitMain;
        private System.Windows.Forms.SplitContainer splitData;
        private System.Windows.Forms.FlowLayoutPanel flowDataBlockButtons;
        private System.Windows.Forms.FlowLayoutPanel flowVariableButtons;
    }
}
