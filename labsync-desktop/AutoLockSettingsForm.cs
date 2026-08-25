using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Sets the auto-lock idle timeout. Requires the admin password (the lock
    /// screen / agent admin credential).
    /// </summary>
    public partial class AutoLockSettingsForm : Form
    {
        private readonly TextBox _passwordBox;
        private readonly NumericUpDown _minutesBox;

        public int Minutes => (int)_minutesBox.Value;

        public AutoLockSettingsForm(int currentMinutes)
        {
            Text = "Auto-Lock Settings";
            Icon = Properties.Resources.icon;
            ClientSize = new Size(420, 214);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var label = new Label
            {
                Text = "Enter the admin password, then set the idle timeout.",
                AutoSize = true,
            };
            label.Location = new Point(20, 16);

            var pwLabel = new Label { Text = "Admin password", AutoSize = true };
            pwLabel.Location = new Point(20, 44);
            _passwordBox = new TextBox
            {
                Font = new Font("Consolas", 12),
                Width = 380,
                UseSystemPasswordChar = true,
                MaxLength = 64,
            };
            _passwordBox.Location = new Point(20, 64);

            var minLabel = new Label { Text = "Minutes of inactivity before auto-lock (0 = off)", AutoSize = true };
            minLabel.Location = new Point(20, 98);
            _minutesBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 180,
                Value = currentMinutes,
                Width = 100,
            };
            _minutesBox.Location = new Point(20, 120);

            var ok = new Button
            {
                Text = "Save",
                Width = 100,
                Height = 32,
                DialogResult = DialogResult.OK,
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
            };
            ok.FlatAppearance.BorderSize = 0;
            ok.Location = new Point(186, 162);

            var cancel = new Button { Text = "Cancel", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
            cancel.Location = new Point(300, 162);

            Controls.Add(label);
            Controls.Add(pwLabel);
            Controls.Add(_passwordBox);
            Controls.Add(minLabel);
            Controls.Add(_minutesBox);
            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            _passwordBox.Focus();
        }

        /// <summary>
        /// Validates the admin password before the change is saved.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                var hash = AdminCredentialStore.LoadHash();
                if (string.IsNullOrWhiteSpace(hash) || !OfflineUnlock.Verify(_passwordBox.Text, hash))
                {
                    MessageBox.Show(this, "Admin password is incorrect.",
                        "Auto-Lock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
            }
            base.OnFormClosing(e);
        }
    }
}
