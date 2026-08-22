using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace labsync_desktop
{
    /// <summary>
    /// Manual registration dialog: the user picks the PC name/number and laboratory,
    /// reviews the specs preview, then registers.
    /// </summary>
    public partial class RegistrationForm : Form
    {
        private readonly TextBox _nameBox;
        private readonly ComboBox _labCombo;
        private readonly NumericUpDown _unitBox;
        private readonly TextBox _previewBox;
        private readonly Label _statusLabel;
        private readonly Button _registerButton;
        private readonly LoadingOverlay _overlay;
        private readonly LabSyncApi _api = new LabSyncApi();
        private List<Laboratory> _laboratories = new List<Laboratory>();

        public string DeviceIdentifier => _nameBox.Text.Trim();
        public string LaboratoryCode { get; private set; }
        public int UnitNumber => (int)_unitBox.Value;

        public JObject Specs => new JObject
        {
            ["os"] = SystemInfo.OsVersion(),
            ["cpu"] = SystemInfo.CpuName(),
            ["memory"] = SystemInfo.TotalMemoryGb(),
            ["storage"] = SystemInfo.StorageSummary(),
            ["gpu"] = SystemInfo.GpuName(),
            ["hostname"] = Environment.MachineName,
            ["agent_version"] = AgentConfig.AgentVersion,
        };

        public RegistrationForm()
        {
            Text = "Register PC with LabSync";
            Icon = Properties.Resources.icon;
            ClientSize = new Size(520, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var intro = new Label
            {
                Text = "Register this PC with the LabSync system. The details below are sent to the server.",
                AutoSize = true,
                ForeColor = Color.FromArgb(90, 90, 90),
            };
            intro.Location = new Point(20, 16);

            var nameLabel = new Label { Text = "PC Name / Number", AutoSize = true };
            nameLabel.Location = new Point(20, 48);
            _nameBox = new TextBox
            {
                Font = new Font("Consolas", 12),
                Width = 380,
                MaxLength = 40,
            };
            _nameBox.Location = new Point(20, 68);
            _nameBox.TextChanged += (s, e) => UpdatePreview();

            var labLabel = new Label { Text = "Laboratory", AutoSize = true };
            labLabel.Location = new Point(20, 104);
            _labCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 380,
            };
            _labCombo.Location = new Point(20, 124);
            _labCombo.SelectedIndexChanged += (s, e) => UpdatePreview();

            var unitLabel = new Label { Text = "Unit Number", AutoSize = true };
            unitLabel.Location = new Point(20, 160);
            _unitBox = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 200,
                Value = 1,
                Width = 120,
            };
            _unitBox.Location = new Point(20, 180);
            if (int.TryParse(AgentConfig.UnitNumberOverride, out var unitOverride) && unitOverride > 0)
            {
                _unitBox.Value = unitOverride;
            }
            _unitBox.ValueChanged += (s, e) => UpdatePreview();

            var previewLabel = new Label { Text = "Specs to be sent", AutoSize = true };
            previewLabel.Location = new Point(20, 216);
            _previewBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Font = new Font("Consolas", 9.5f),
                BackColor = Color.FromArgb(28, 28, 28),
                ForeColor = Color.FromArgb(230, 230, 230),
                Width = 480,
                Height = 140,
            };
            _previewBox.Location = new Point(20, 236);

            _statusLabel = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(190, 40, 40),
            };
            _statusLabel.Location = new Point(20, 390);

            _overlay = new LoadingOverlay();
            Controls.Add(_overlay);
            _overlay.Location = Point.Empty;
            _overlay.Size = ClientSize;

            _registerButton = new Button
            {
                Text = "Register",
                Width = 120,
                Height = 36,
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.OK,
            };
            _registerButton.FlatAppearance.BorderSize = 0;
            _registerButton.Location = new Point(260, 424);
            _registerButton.Click += (s, e) => ValidateAndRegister();

            var cancel = new Button { Text = "Cancel", Width = 120, Height = 36, DialogResult = DialogResult.Cancel };
            cancel.Location = new Point(390, 424);

            Controls.Add(intro);
            Controls.Add(nameLabel);
            Controls.Add(_nameBox);
            Controls.Add(labLabel);
            Controls.Add(_labCombo);
            Controls.Add(unitLabel);
            Controls.Add(_unitBox);
            Controls.Add(previewLabel);
            Controls.Add(_previewBox);
            Controls.Add(_statusLabel);
            Controls.Add(_registerButton);
            Controls.Add(cancel);

            AcceptButton = _registerButton;
            CancelButton = cancel;
            Shown += async (s, e) => await LoadLaboratoriesAsync();
            _nameBox.Focus();
        }

        private async Task LoadLaboratoriesAsync()
        {
            _statusLabel.ForeColor = Color.FromArgb(90, 90, 90);
            _statusLabel.Text = "Loading laboratories...";
            _overlay.Show("Loading laboratories...");
            try
            {
                _laboratories = await _api.GetLaboratoriesAsync();
                _labCombo.Items.Clear();
                foreach (var lab in _laboratories)
                {
                    _labCombo.Items.Add(string.IsNullOrEmpty(lab.Name) ? lab.Code : lab.Name + "  (" + lab.Code + ")");
                }
                if (_labCombo.Items.Count > 0)
                {
                    _labCombo.SelectedIndex = 0;
                }
                _statusLabel.Text = _laboratories.Count == 0 ? "No laboratories were returned by the server." : string.Empty;
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.FromArgb(190, 40, 40);
                _statusLabel.Text = "Could not load laboratories: " + ex.Message;
            }
            finally
            {
                _overlay.Hide();
            }
            UpdatePreview();
        }

        private void ValidateAndRegister()
        {
            if (string.IsNullOrWhiteSpace(_nameBox.Text))
            {
                ShowError("Please enter the PC name / number.");
                return;
            }
            if (_labCombo.SelectedIndex < 0 || _labCombo.SelectedIndex >= _laboratories.Count)
            {
                ShowError("Please select a laboratory.");
                return;
            }
            LaboratoryCode = _laboratories[_labCombo.SelectedIndex].Code;
        }

        private void ShowError(string message)
        {
            _statusLabel.ForeColor = Color.FromArgb(190, 40, 40);
            _statusLabel.Text = message;
        }

        private void UpdatePreview()
        {
            var lab = _labCombo.SelectedIndex >= 0 && _labCombo.SelectedIndex < _laboratories.Count
                ? _laboratories[_labCombo.SelectedIndex].Code
                : "(select laboratory)";
            _previewBox.Text = SystemInfo.ComposePreview(
                string.IsNullOrWhiteSpace(_nameBox.Text) ? "(not set)" : _nameBox.Text.Trim(),
                lab,
                ((int)_unitBox.Value).ToString());
        }
    }
}
