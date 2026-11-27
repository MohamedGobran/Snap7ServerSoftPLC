using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SnapServerSoftPLC
{
    /// <summary>
    /// Configures value simulation (counter, random, random walk, waveforms) for one or
    /// more variables of the same data type.
    /// </summary>
    public class SimulationConfigDialog : Form
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public VariableSimulation Result { get; private set; } = new VariableSimulation();

        private readonly string dataType;
        private readonly bool isBool;

        private Label lblTarget = null!;
        private Label lblMode = null!;
        private ComboBox cmbMode = null!;
        private Label lblMin = null!;
        private NumericUpDown numMin = null!;
        private Label lblMax = null!;
        private NumericUpDown numMax = null!;
        private Label lblStep = null!;
        private NumericUpDown numStep = null!;
        private Label lblInterval = null!;
        private NumericUpDown numInterval = null!;
        private Label lblPeriod = null!;
        private NumericUpDown numPeriod = null!;
        private Label lblHelp = null!;
        private Label lblValidation = null!;
        private Button btnOK = null!;
        private Button btnCancel = null!;

        private sealed class ModeItem
        {
            public SimulationMode Mode { get; }
            private readonly string text;
            public ModeItem(SimulationMode mode, string text) { Mode = mode; this.text = text; }
            public override string ToString() => text;
        }

        public SimulationConfigDialog(IReadOnlyList<PLCVariable> variables, int dbNumber)
        {
            if (variables.Count == 0)
                throw new ArgumentException("At least one variable is required", nameof(variables));

            dataType = variables[0].DataType;
            isBool = dataType == "BOOL";

            InitializeComponent();

            lblTarget.Text = variables.Count == 1
                ? $"Variable: DB{dbNumber}.{variables[0].Name} ({dataType} at {variables[0].FullAddress})"
                : $"{variables.Count} variables of type {dataType} in DB{dbNumber}";

            ConfigureRanges();
            LoadSettings(variables[0].Simulation);
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            lblTarget = new Label();
            lblMode = new Label();
            cmbMode = new ComboBox();
            lblMin = new Label();
            numMin = new NumericUpDown();
            lblMax = new Label();
            numMax = new NumericUpDown();
            lblStep = new Label();
            numStep = new NumericUpDown();
            lblInterval = new Label();
            numInterval = new NumericUpDown();
            lblPeriod = new Label();
            numPeriod = new NumericUpDown();
            lblHelp = new Label();
            lblValidation = new Label();
            btnOK = new Button();
            btnCancel = new Button();

            Text = "Variable Simulation";
            ClientSize = new Size(470, 370);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            lblTarget.Location = new Point(12, 12);
            lblTarget.Size = new Size(446, 20);
            lblTarget.Font = new Font(Font, FontStyle.Bold);

            lblMode.Text = "Simulation:";
            lblMode.Location = new Point(12, 48);
            lblMode.AutoSize = true;
            cmbMode.Location = new Point(150, 45);
            cmbMode.Size = new Size(250, 23);
            cmbMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMode.SelectedIndexChanged += (s, e) => UpdateFieldStates();

            AddRow(lblMin, "Minimum:", numMin, 82);
            AddRow(lblMax, "Maximum:", numMax, 112);
            AddRow(lblStep, "Step:", numStep, 142);
            AddRow(lblInterval, "Update every (ms):", numInterval, 172);
            AddRow(lblPeriod, "Period (s):", numPeriod, 202);

            numMin.ValueChanged += (s, e) => ValidateInput();
            numMax.ValueChanged += (s, e) => ValidateInput();
            numStep.ValueChanged += (s, e) => ValidateInput();

            lblHelp.Location = new Point(12, 238);
            lblHelp.Size = new Size(446, 60);
            lblHelp.ForeColor = SystemColors.GrayText;

            lblValidation.Location = new Point(12, 302);
            lblValidation.Size = new Size(446, 20);
            lblValidation.ForeColor = Color.Red;

            btnOK.Text = "OK";
            btnOK.Location = new Point(302, 332);
            btnOK.Size = new Size(75, 27);
            btnOK.Click += BtnOK_Click;

            btnCancel.Text = "Cancel";
            btnCancel.Location = new Point(383, 332);
            btnCancel.Size = new Size(75, 27);
            btnCancel.DialogResult = DialogResult.Cancel;

            Controls.AddRange(new Control[]
            {
                lblTarget, lblMode, cmbMode,
                lblMin, numMin, lblMax, numMax, lblStep, numStep,
                lblInterval, numInterval, lblPeriod, numPeriod,
                lblHelp, lblValidation, btnOK, btnCancel
            });

            AcceptButton = btnOK;
            CancelButton = btnCancel;
            ResumeLayout(false);
        }

        private void AddRow(Label label, string text, NumericUpDown input, int y)
        {
            label.Text = text;
            label.Location = new Point(12, y + 3);
            label.AutoSize = true;
            input.Location = new Point(150, y);
            input.Size = new Size(150, 23);
            input.ThousandsSeparator = false;
        }

        private void ConfigureRanges()
        {
            foreach (var mode in SimulationTypes.ModesFor(dataType))
                cmbMode.Items.Add(new ModeItem(mode, VariableSimulation.DisplayName(mode, dataType)));

            bool isReal = dataType == "REAL";
            var (typeMin, typeMax) = SimulationTypes.Range(dataType);
            decimal lo = isReal ? -1_000_000_000_000m : (decimal)typeMin;
            decimal hi = isReal ? 1_000_000_000_000m : (decimal)typeMax;
            int decimals = isReal ? 3 : 0;
            decimal increment = isReal ? 0.1m : 1m;

            foreach (var num in new[] { numMin, numMax })
            {
                num.Minimum = lo;
                num.Maximum = hi;
                num.DecimalPlaces = decimals;
                num.Increment = increment;
            }

            numStep.Minimum = -(hi - lo);
            numStep.Maximum = hi - lo;
            numStep.DecimalPlaces = decimals;
            numStep.Increment = increment;

            numInterval.Minimum = VariableSimulation.MinIntervalMs;
            numInterval.Maximum = 3_600_000;
            numInterval.Increment = 100;

            numPeriod.Minimum = 0.1m;
            numPeriod.Maximum = 86_400m;
            numPeriod.DecimalPlaces = 1;
            numPeriod.Increment = 1;
        }

        private void LoadSettings(VariableSimulation sim)
        {
            var item = cmbMode.Items.Cast<ModeItem>().FirstOrDefault(i => i.Mode == sim.Mode);
            cmbMode.SelectedItem = item ?? cmbMode.Items[0];

            SetValue(numMin, sim.Min);
            SetValue(numMax, sim.Max);
            SetValue(numStep, sim.Step);
            SetValue(numInterval, sim.IntervalMs);
            SetValue(numPeriod, sim.PeriodSec);

            if (isBool)
            {
                SetValue(numMin, 0);
                SetValue(numMax, 1);
                SetValue(numStep, 1);
            }

            UpdateFieldStates();
        }

        private static void SetValue(NumericUpDown num, double value)
        {
            decimal d = double.IsFinite(value) && Math.Abs(value) < 7.9e27 ? (decimal)value : 0m;
            num.Value = Math.Clamp(d, num.Minimum, num.Maximum);
        }

        private SimulationMode SelectedMode =>
            (cmbMode.SelectedItem as ModeItem)?.Mode ?? SimulationMode.None;

        private void UpdateFieldStates()
        {
            var mode = SelectedMode;
            bool active = mode != SimulationMode.None;

            numMin.Enabled = lblMin.Enabled = active && !isBool;
            numMax.Enabled = lblMax.Enabled = active && !isBool;
            numStep.Enabled = lblStep.Enabled = active && !isBool && VariableSimulation.UsesStep(mode);
            numInterval.Enabled = lblInterval.Enabled = active;
            numPeriod.Enabled = lblPeriod.Enabled = active && VariableSimulation.UsesPeriod(mode);

            lblStep.Text = mode == SimulationMode.RandomWalk ? "Max change:" : "Step:";
            lblInterval.Text = VariableSimulation.UsesPeriod(mode) ? "Sample every (ms):" : "Update every (ms):";

            lblHelp.Text = GetHelpText(mode) +
                (active ? "\r\nValues are generated only while the PLC is running." : "");

            ValidateInput();
        }

        private string GetHelpText(SimulationMode mode)
        {
            if (isBool)
            {
                return mode switch
                {
                    SimulationMode.Counter => "Flips between FALSE and TRUE every interval.",
                    SimulationMode.Random => "Random TRUE or FALSE every interval.",
                    SimulationMode.Square => "TRUE for the first half of the period, FALSE for the second half.",
                    _ => "The value stays as it is. Use Update Value or a client write to change it."
                };
            }

            return mode switch
            {
                SimulationMode.Counter => "Adds Step every interval and wraps back to Minimum after passing Maximum " +
                                          "(to Maximum when Step is negative). A client can reset it by writing the variable.",
                SimulationMode.Random => "A new random value between Minimum and Maximum every interval.",
                SimulationMode.RandomWalk => "Drifts up or down by at most the max change every interval, staying between " +
                                             "Minimum and Maximum. Looks like a real sensor (temperature, level, pressure).",
                SimulationMode.Sine => "Smooth wave between Minimum and Maximum; one full cycle takes the period.",
                SimulationMode.Triangle => "Ramps linearly Minimum → Maximum → Minimum over one period.",
                SimulationMode.Sawtooth => "Ramps linearly Minimum → Maximum over one period, then jumps back to Minimum.",
                SimulationMode.Square => "Maximum for the first half of the period, Minimum for the second half.",
                _ => "The value stays as it is. Use Update Value or a client write to change it."
            };
        }

        private bool ValidateInput()
        {
            string error = "";
            var mode = SelectedMode;

            if (mode != SimulationMode.None && !isBool)
            {
                if (numMax.Value <= numMin.Value)
                    error = "Maximum must be greater than Minimum.";
                else if (VariableSimulation.UsesStep(mode) && numStep.Value == 0)
                    error = mode == SimulationMode.Counter ? "Step must not be 0." : "Max change must not be 0.";
            }

            lblValidation.Text = error;
            btnOK.Enabled = error.Length == 0;
            return btnOK.Enabled;
        }

        private void BtnOK_Click(object? sender, EventArgs e)
        {
            if (!ValidateInput())
                return;

            Result = new VariableSimulation
            {
                Mode = SelectedMode,
                Min = (double)numMin.Value,
                Max = (double)numMax.Value,
                Step = (double)numStep.Value,
                IntervalMs = (int)numInterval.Value,
                PeriodSec = (double)numPeriod.Value
            };
            Result.NormalizeFor(dataType);

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
