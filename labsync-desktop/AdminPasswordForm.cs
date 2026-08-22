using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Dialog to set / change the local lock-screen admin password.
    /// Changing requires the current password (verified against the stored hash).
    /// The password is never stored in plaintext — only the salted hash is kept.
    /// </summary>
    public partial class AdminPasswordForm : Form
    {
        private readonly bool _requireCurrent;
        private readonly TextBox _currentBox;
        private readonly TextBox _passwordBox;
        private readonly TextBox _confirmBox;

        public string NewPassword => _passwordBox.Text;

        public AdminPasswordForm()
        {
            _requireCurrent = AdminCredentialStore.HasLocalHash();

            Text = _requireCurrent ? "Change Admin Password" : "Set Admin Password";
            Icon = Properties.Resources.icon;
            ClientSize = new Size(420, _requireCurrent ? 288 : 226);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var y = 16;

            var label = new Label
            {
                Text = _requireCurrent ? "Enter the current password, then choose a new one." : "Set the lock screen admin password:",
                AutoSize = true,
            };
            label.Location = new Point(20, y);
            Controls.Add(label);
            y += 30;

            if (_requireCurrent)
            {
                var curLabel = new Label { Text = "Current password", AutoSize = true };
                curLabel.Location = new Point(20, y);
                _currentBox = new TextBox
                {
                    Font = new Font("Consolas", 12),
                    Width = 380,
                    UseSystemPasswordChar = true,
                    MaxLength = 64,
                };
                _currentBox.Location = new Point(20, y + 20);
                Controls.Add(curLabel);
                Controls.Add(_currentBox);
                y += 54;
            }

            var pwLabel = new Label { Text = "New password", AutoSize = true };
            pwLabel.Location = new Point(20, y);
            _passwordBox = new TextBox
            {
                Font = new Font("Consolas", 12),
                Width = 380,
                UseSystemPasswordChar = true,
                MaxLength = 64,
            };
            _passwordBox.Location = new Point(20, y + 20);
            Controls.Add(pwLabel);
            Controls.Add(_passwordBox);
            y += 54;

            var cfLabel = new Label { Text = "Confirm password", AutoSize = true };
            cfLabel.Location = new Point(20, y);
            _confirmBox = new TextBox
            {
                Font = new Font("Consolas", 12),
                Width = 380,
                UseSystemPasswordChar = true,
                MaxLength = 64,
            };
            _confirmBox.Location = new Point(20, y + 20);
            Controls.Add(cfLabel);
            Controls.Add(_confirmBox);
            y += 56;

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
            ok.Location = new Point(186, y);

            var cancel = new Button { Text = "Cancel", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
            cancel.Location = new Point(300, y);

            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            (_currentBox ?? _passwordBox).Focus();
        }

        /// <summary>
        /// Validates the dialog before it returns OK: the current password must
        /// match the stored hash, and the new password must be filled and match.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                if (_requireCurrent)
                {
                    var hash = AdminCredentialStore.LoadHash();
                    if (string.IsNullOrWhiteSpace(hash) || !OfflineUnlock.Verify(_currentBox.Text, hash))
                    {
                        MessageBox.Show(this, "Current password is incorrect.",
                            "Admin Password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        e.Cancel = true;
                        return;
                    }
                }

                var password = _passwordBox.Text;
                if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
                {
                    MessageBox.Show(this, "Please enter a password of at least 4 characters.",
                        "Admin Password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
                if (password != _confirmBox.Text)
                {
                    MessageBox.Show(this, "Passwords do not match.",
                        "Admin Password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
            }
            base.OnFormClosing(e);
        }
    }
}
