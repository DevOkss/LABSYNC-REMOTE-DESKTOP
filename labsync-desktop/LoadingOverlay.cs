using System;
using System.Drawing;
using System.Windows.Forms;
using WinPanel = System.Windows.Forms.Panel;

namespace labsync_desktop
{
    /// <summary>
    /// Full-form translucent overlay with a centered message, shown while an
    /// operation is in progress. Covers the whole parent and blocks input until
    /// it is hidden.
    /// </summary>
    public class LoadingOverlay : Control
    {
        private readonly RoundedPanel _card;
        private readonly Label _message;

        public LoadingOverlay()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Visible = false;
            TabStop = false;
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _card = new RoundedPanel
            {
                Size = new Size(360, 120),
                BackColor = Color.FromArgb(235, 46, 10, 16),
                BorderColor = Color.FromArgb(90, 24, 32),
                CornerRadius = 12,
            };

            _message = new Label
            {
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                AutoSize = true,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            _card.Controls.Add(_message);
            Controls.Add(_card);

            Resize += (s, e) => CenterCard();
        }

        public void Show(string message)
        {
            _message.Text = message;
            CenterCard();
            BringToFront();
            Visible = true;
            Invalidate();
        }

        public new void Hide()
        {
            Visible = false;
            Invalidate();
        }

        private void CenterCard()
        {
            _card.Location = new Point(
                Math.Max(0, (ClientSize.Width - _card.Width) / 2),
                Math.Max(0, (ClientSize.Height - _card.Height) / 2));
            _message.Location = new Point(
                Math.Max(0, (_card.Width - _message.Width) / 2),
                Math.Max(0, (_card.Height - _message.Height) / 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Color.FromArgb(150, 20, 4, 8)))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }
        }
    }
}
