using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Fullscreen, topmost lock overlay shown while the PC is locked.
    /// Provides an entry point for a student access code or an emergency admin unlock.
    /// </summary>
    public partial class LockScreen : Form
    {
        private static LockScreen _instance;
        private static readonly object Sync = new object();
        private TextBox _codeBox;

        /// <summary>Raised when the user submits a student access code for validation.</summary>
        public static event Func<string, bool> AccessCodeSubmitted;

        /// <summary>Raised when an emergency admin unlock credential is submitted.</summary>
        public static event Func<string, bool> AdminUnlockRequested;

        public static void Open()
        {
            lock (Sync)
            {
                if (_instance == null || _instance.IsDisposed)
                {
                    _instance = new LockScreen();
                }

                _instance.InvokeIfNeeded(() =>
                {
                    _instance.Show();
                    _instance.Activate();
                    _instance.TopMost = true;
                    _instance.BringToFront();
                    _instance._codeBox?.Focus();
                });
            }
        }

        public static void CloseOverlay()
        {
            lock (Sync)
            {
                _instance?.InvokeIfNeeded(() => _instance.Hide());
            }
        }

        public static void ShowMessage(string message, bool isError)
        {
            lock (Sync)
            {
                if (_instance == null || _instance.IsDisposed)
                {
                    return;
                }

                _instance.InvokeIfNeeded(() =>
                {
                    _instance._feedback.ForeColor = isError ? Color.FromArgb(255, 200, 120) : Color.FromArgb(180, 255, 180);
                    _instance._feedback.Text = message;
                    _instance._feedback.Visible = true;
                });
            }
        }

        private Label _feedback;

        private LockScreen()
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds;
            TopMost = true;
            ShowInTaskbar = false;
            ControlBox = false;
            BackColor = Color.FromArgb(128, 0, 0);

            var label = new Label
            {
                Text = "PC LOCKED",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 36, FontStyle.Bold),
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter,
            };

            var sub = new Label
            {
                Text = "This unit is locked by the laboratory administrator.\r\nEnter your access code below to unlock.",
                ForeColor = Color.FromArgb(230, 230, 230),
                Font = new Font("Segoe UI", 14),
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _codeBox = new TextBox
            {
                Font = new Font("Consolas", 24, FontStyle.Bold),
                MaxLength = 24,
                CharacterCasing = CharacterCasing.Upper,
                TextAlign = HorizontalAlignment.Center,
                Width = 320,
                Height = 48,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(128, 0, 0),
            };

            var unlockButton = new Button
            {
                Text = "Unlock",
                Width = 140,
                Height = 40,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(128, 0, 0),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
            };
            unlockButton.FlatAppearance.BorderSize = 0;

            var adminLink = new Label
            {
                Text = "Administrator? Click here for emergency unlock.",
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                Cursor = Cursors.Hand,
            };

            _feedback = new Label
            {
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12),
                AutoSize = true,
                Visible = false,
            };

            void SubmitCode()
            {
                var code = _codeBox.Text.Trim();
                if (string.IsNullOrEmpty(code))
                {
                    return;
                }
                _codeBox.Enabled = false;
                unlockButton.Enabled = false;
                var ok = AccessCodeSubmitted?.Invoke(code) ?? false;
                if (!ok)
                {
                    _codeBox.Enabled = true;
                    unlockButton.Enabled = true;
                    _codeBox.SelectAll();
                }
            }

            _codeBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; SubmitCode(); } };
            unlockButton.Click += (s, e) => SubmitCode();
            adminLink.Click += (s, e) => AdminUnlockRequested?.Invoke(null);

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(adminLink);
            panel.Controls.Add(_feedback);
            panel.Controls.Add(unlockButton);
            panel.Controls.Add(_codeBox);
            panel.Controls.Add(sub);
            panel.Controls.Add(label);

            panel.Resize += (s, e) =>
            {
                var cx = panel.ClientSize.Width / 2;
                var cy = panel.ClientSize.Height / 2;
                label.Left = cx - label.Width / 2;
                label.Top = cy - 150;
                sub.Left = cx - sub.Width / 2;
                sub.Top = cy - 70;
                _codeBox.Left = cx - _codeBox.Width / 2;
                _codeBox.Top = cy - 20;
                unlockButton.Left = cx - unlockButton.Width / 2;
                unlockButton.Top = cy + 40;
                _feedback.Left = cx - _feedback.Width / 2;
                _feedback.Top = cy + 95;
                adminLink.Left = cx - adminLink.Width / 2;
                adminLink.Top = cy + 130;
            };

            Controls.Add(panel);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) e.Handled = true; };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            return true;
        }
    }

    internal static class ControlExtensions
    {
        public static void InvokeIfNeeded(this Control control, Action action)
        {
            if (control.InvokeRequired)
            {
                control.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
    }
}