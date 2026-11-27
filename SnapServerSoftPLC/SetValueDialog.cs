using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SnapServerSoftPLC
{
    /// <summary>
    /// Sets one or more variables to their simulation start value or to a typed value (F013).
    /// Shows, per variable, exactly what it will get before anything is applied.
    /// </summary>
    public class SetValueDialog : Form
    {
        /// <summary>True: reset to start values. False: use <see cref="TypedValue"/>.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool UseStartValue { get; private set; } = true;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TypedValue { get; private set; } = "";

        private readonly IReadOnlyList<PLCVariable> variables;

        private Label lblTarget = null!;
        private RadioButton rbStart = null!;
        private RadioButton rbTyped = null!;
        private TextBox txtValue = null!;
        private Label lblPreview = null!;
        private TextBox txtPreview = null!;
        private Label lblValidation = null!;
        private Button btnApply = null!;
        private Button btnCancel = null!;

        public SetValueDialog(IReadOnlyList<PLCVariable> variables, int dbNumber)
        {
            if (variables.Count == 0)
                throw new ArgumentException("At least one variable is required", nameof(variables));
            this.variables = variables;

            InitializeComponent();

            lblTarget.Text = variables.Count == 1
                ? $"DB{dbNumber}.{variables[0].Name} ({Describe(variables[0])})"
                : $"{variables.Count} variables selected in DB{dbNumber}";

            // Pre-fill the typed value with the current value when all selected variables agree.
            var current = variables.Select(v => VariableValueResolver.Format(v.Value)).Distinct().ToList();
            if (current.Count == 1)
                txtValue.Text = current[0];

            UpdatePreview();
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            lblTarget = new Label();
            rbStart = new RadioButton();
            rbTyped = new RadioButton();
            txtValue = new TextBox();
            lblPreview = new Label();
            txtPreview = new TextBox();
            lblValidation = new Label();
            btnApply = new Button();
            btnCancel = new Button();

            Text = "Set Value";
            ClientSize = new Size(500, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            lblTarget.Location = new Point(12, 12);
            lblTarget.Size = new Size(476, 20);
            lblTarget.Font = new Font(Font, FontStyle.Bold);
            lblTarget.AutoEllipsis = true;

            rbStart.Text = "Start value (default) - where each variable's simulation begins";
            rbStart.Location = new Point(14, 44);
            rbStart.Size = new Size(474, 22);
            rbStart.Checked = true;
            rbStart.CheckedChanged += (s, e) => UpdatePreview();

            rbTyped.Text = "This value:";
            rbTyped.Location = new Point(14, 74);
            rbTyped.Size = new Size(95, 22);
            rbTyped.CheckedChanged += (s, e) => UpdatePreview();

            txtValue.Location = new Point(112, 73);
            txtValue.Size = new Size(170, 23);
            txtValue.TextChanged += (s, e) =>
            {
                if (!rbTyped.Checked && txtValue.Focused)
                    rbTyped.Checked = true; // typing means "this value"
                UpdatePreview();
            };
            txtValue.Enter += (s, e) => rbTyped.Checked = true;

            lblPreview.Text = "Each variable will get:";
            lblPreview.Location = new Point(12, 110);
            lblPreview.AutoSize = true;

            txtPreview.Location = new Point(12, 130);
            txtPreview.Size = new Size(476, 180);
            txtPreview.Multiline = true;
            txtPreview.ReadOnly = true;
            txtPreview.ScrollBars = ScrollBars.Vertical;
            txtPreview.WordWrap = false;
            txtPreview.TabStop = false;

            lblValidation.Location = new Point(12, 316);
            lblValidation.Size = new Size(476, 36);
            lblValidation.ForeColor = Color.Firebrick;

            btnApply.Text = "Apply";
            btnApply.Location = new Point(322, 360);
            btnApply.Size = new Size(80, 28);
            btnApply.Click += (s, e) =>
            {
                UseStartValue = rbStart.Checked;
                TypedValue = txtValue.Text;
                DialogResult = DialogResult.OK;
            };

            btnCancel.Text = "Cancel";
            btnCancel.Location = new Point(408, 360);
            btnCancel.Size = new Size(80, 28);
            btnCancel.DialogResult = DialogResult.Cancel;

            Controls.AddRange(new Control[] { lblTarget, rbStart, rbTyped, txtValue, lblPreview, txtPreview, lblValidation, btnApply, btnCancel });
            AcceptButton = btnApply;
            CancelButton = btnCancel;

            ResumeLayout(false);
        }

        /// <summary>Recomputes what every variable gets and enables Apply only when all of them are valid.</summary>
        private void UpdatePreview()
        {
            string? typed = rbStart.Checked ? null : txtValue.Text;
            if (typed != null && typed.Trim().Length == 0 && variables.Any(v => v.DataType != "STRING"))
            {
                txtPreview.Text = "";
                lblValidation.Text = "Type a value, or choose Start value.";
                btnApply.Enabled = false;
                return;
            }

            var preview = new StringBuilder();
            var errors = new List<string>();
            foreach (var variable in variables)
            {
                if (VariableValueResolver.TryResolve(variable, typed, out var result, out var error))
                {
                    preview.Append(variable.Name).Append("  →  ").Append(VariableValueResolver.Format(result.Value));
                    if (result.Note != null)
                        preview.Append("   (").Append(result.Note).Append(')');
                    preview.Append("      [").Append(Describe(variable)).Append(']').Append("\r\n");
                }
                else
                {
                    preview.Append("✗ ").Append(variable.Name).Append(": ").Append(error).Append("\r\n");
                    errors.Add($"{variable.Name}: {error}");
                }
            }

            txtPreview.Text = preview.ToString();
            lblValidation.Text = errors.Count == 0
                ? ""
                : errors.Count == 1 ? errors[0] : $"{errors.Count} variables can't take this value; see the list above.";
            btnApply.Enabled = errors.Count == 0;
        }

        private static string Describe(PLCVariable variable)
        {
            var simulation = variable.Simulation;
            string sim = simulation.IsActive
                ? VariableSimulation.DisplayName(simulation.Mode, variable.DataType).ToLowerInvariant()
                : "not simulated";
            return $"{variable.DataType}, {sim}";
        }
    }
}
