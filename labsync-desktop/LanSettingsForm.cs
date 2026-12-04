using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    public class LanSettingsForm : Form
    {
        private readonly LanSettings _settings;
        private CheckBox _enabledCheck;
        private TextBox _hostBox;
        private NumericUpDown _portBox;
        private TextBox _secretBox;
        private Label _secretHint;
        private Label _hostHint;

        public LanSettings Settings { get; private set; }

        public LanSettingsForm(LanSettings settings)
        {
            _settings = settings ?? new LanSettings();
            _settings.Normalize();

            Text = "Mother PC Connection";
            Icon = Properties.Resources.icon;
            ClientSize = new Size(590, 386);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            BuildUi();
            LoadSettings();
        }

        private void BuildUi()
        {
            var title = new Label
            {
                Text = "MOTHER PC CONNECTION",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 0, 0),
                AutoSize = true,
                Location = new Point(20, 14),
            };
            var subtitle = new Label
            {
                Text = "Connect this agent to the Mother PC over the trusted LAN.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 46),
            };

            _enabledCheck = new CheckBox
            {
                Text = "Connect this PC to the Mother PC",
                AutoSize = true,
                Location = new Point(160, 80),
            };
            _enabledCheck.CheckedChanged += (s, e) => UpdateEnabledState();

            var hostLabel = new Label { Text = "Mother PC address", AutoSize = true, Location = new Point(22, 118) };
            _hostBox = new TextBox
            {
                Location = new Point(160, 114),
                Width = 250,
                MaxLength = 64,
            };
            _hostHint = new Label
            {
                Text = "Example: 192.168.1.10",
                ForeColor = Color.FromArgb(130, 130, 130),
                AutoSize = true,
                Location = new Point(420, 118),
            };

            var portLabel = new Label { Text = "TCP port", AutoSize = true, Location = new Point(22, 156) };
            _portBox = new NumericUpDown
            {
                Location = new Point(160, 152),
                Width = 100,
                Minimum = 1,
                Maximum = 65535,
            };

            var secretLabel = new Label { Text = "Shared secret", AutoSize = true, Location = new Point(22, 194) };
            _secretBox = new TextBox
            {
                Location = new Point(160, 190),
                Width = 300,
                MaxLength = 256,
                Font = new Font("Consolas", 9),
            };
            var generate = new Button
            {
                Text = "Paste from Mother",
                Location = new Point(468, 188),
                Width = 102,
                Height = 27,
            };
            generate.Click += (s, e) => PasteSecret();
            var copy = new Button
            {
                Text = "Copy",
                Location = new Point(160, 222),
                Width = 82,
                Height = 27,
            };
            copy.Click += (s, e) => CopySecret();
            _secretHint = new Label
            {
                Text = "Use the same secret as the Mother PC.",
                ForeColor = Color.FromArgb(130, 130, 130),
                AutoSize = true,
                Location = new Point(252, 228),
            };

            var note = new Label
            {
                Text = "The secret is protected with Windows DPAPI for this Windows user.\r\n" +
                       "The Mother PC address is the IPv4 address shown in its Network Settings.",
                ForeColor = Color.FromArgb(110, 110, 110),
                AutoSize = true,
                Location = new Point(22, 266),
            };

            var save = new Button
            {
                Text = "Save",
                Width = 110,
                Height = 34,
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(328, 332),
            };
            save.FlatAppearance.BorderSize = 0;
            save.Click += (s, e) => SaveAndClose();

            var cancel = new Button
            {
                Text = "Cancel",
                Width = 110,
                Height = 34,
                DialogResult = DialogResult.Cancel,
                Location = new Point(448, 332),
            };

            Controls.Add(title);
            Controls.Add(subtitle);
            Controls.Add(_enabledCheck);
            Controls.Add(hostLabel);
            Controls.Add(_hostBox);
            Controls.Add(_hostHint);
            Controls.Add(portLabel);
            Controls.Add(_portBox);
            Controls.Add(secretLabel);
            Controls.Add(_secretBox);
            Controls.Add(generate);
            Controls.Add(copy);
            Controls.Add(_secretHint);
            Controls.Add(note);
            Controls.Add(save);
            Controls.Add(cancel);

            AcceptButton = save;
            CancelButton = cancel;
        }

        private void LoadSettings()
        {
            _enabledCheck.Checked = _settings.IsClient;
            _hostBox.Text = _settings.HostAddress;
            _portBox.Value = Math.Max(_portBox.Minimum, Math.Min(_portBox.Maximum, _settings.Port));
            _secretBox.Text = _settings.Secret;
            UpdateEnabledState();
        }

        private void UpdateEnabledState()
        {
            var enabled = _enabledCheck.Checked;
            _hostBox.Enabled = enabled;
            _portBox.Enabled = enabled;
            _secretBox.Enabled = enabled;
        }

        private void PasteSecret()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    _secretBox.Text = Clipboard.GetText().Trim();
                }
            }
            catch
            {
                MessageBox.Show(this, "Could not read the clipboard.", "Mother PC Connection",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopySecret()
        {
            if (string.IsNullOrWhiteSpace(_secretBox.Text))
            {
                return;
            }

            try
            {
                Clipboard.SetText(_secretBox.Text);
                _secretHint.Text = "Secret copied to clipboard.";
                _secretHint.ForeColor = Color.FromArgb(46, 160, 67);
            }
            catch
            {
                MessageBox.Show(this, "Could not copy the secret.", "Mother PC Connection",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SaveAndClose()
        {
            var settings = new LanSettings
            {
                Role = _enabledCheck.Checked ? LanSettings.RoleClient : LanSettings.RoleOff,
                HostAddress = _hostBox.Text.Trim(),
                Port = (int)_portBox.Value,
                Secret = _secretBox.Text.Trim(),
            };
            settings.Normalize();

            if (settings.IsEnabled && !LanSettingsStore.TryReadSecret(settings.Secret, out _))
            {
                MessageBox.Show(this,
                    "Enter the shared secret from the Mother PC (Base64, at least 16 bytes).",
                    "Mother PC Connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (settings.IsClient && string.IsNullOrWhiteSpace(settings.HostAddress))
            {
                MessageBox.Show(this, "Enter the Mother PC's IPv4 address.",
                    "Mother PC Connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _hostBox.Focus();
                return;
            }

            Settings = settings;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
