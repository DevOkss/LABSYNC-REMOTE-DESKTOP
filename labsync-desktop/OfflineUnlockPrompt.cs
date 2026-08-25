using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Small prompt for a credential (emergency admin unlock or unregister).
    /// </summary>
    public partial class OfflineUnlockPrompt : Form
    {
        private readonly TextBox _credentialBox;

        public string Credential => _credentialBox.Text;

        public OfflineUnlockPrompt() : this("Enter the emergency admin credential:", "Emergency Unlock")
        {
        }

        public OfflineUnlockPrompt(string promptText, string title, string okText = "Unlock")
        {
            Text = title;
            Icon = Properties.Resources.icon;
            ClientSize = new Size(420, 180);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            TopMost = true;

            var label = new Label
            {
                Text = promptText,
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

            var ok = new Button { Text = okText, Width = 100, Height = 34, DialogResult = DialogResult.OK };
            ok.Location = new Point(186, 120);

            var cancel = new Button { Text = "Cancel", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };
            cancel.Location = new Point(300, 120);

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