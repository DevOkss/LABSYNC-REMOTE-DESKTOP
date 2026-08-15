using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Small prompt for the emergency offline admin credential.
    /// </summary>
    public partial class OfflineUnlockPrompt : Form
    {
        private readonly TextBox _credentialBox;

        public string Credential => _credentialBox.Text;

        public OfflineUnlockPrompt()
        {
            Text = "Emergency Unlock";
            ClientSize = new Size(420, 180);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;

            var label = new Label
            {
                Text = "Enter the emergency admin credential:",
                AutoSize = true,
            };
            label.Location = new Point(20, 18);

            _credentialBox = new TextBox
            {
                Font = new Font("Consolas", 14, FontStyle.Bold),
                Width = 380,
                UseSystemPasswordChar = true,
            };
            _credentialBox.Location = new Point(20, 50);

            var ok = new Button { Text = "Unlock", Width = 100, Height = 34, DialogResult = DialogResult.OK };
            ok.Location = new Point(220, 120);

            var cancel = new Button { Text = "Cancel", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };
            cancel.Location = new Point(330, 120);

            Controls.Add(label);
            Controls.Add(_credentialBox);
            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            _credentialBox.Focus();
        }
    }
}