// ==========================================================================================
// LabSync - Student Access Login Screen
// WinForms (.NET) + ReaLTaiizor UI library
// ------------------------------------------------------------------------------------------
// NuGet:   Install-Package ReaLTaiizor
// Assets:  Copy "bg.png" (the reference background) into the output folder
//          (bin\Debug\...) and set its Build Action to "Content" / "Copy if newer",
//          or embed it as a resource and load it from there instead.
//
// ReaLTaiizor is used for the interactive controls (the access-key input and the two
// buttons: the arrow "submit" button and "SIGN IN ADMIN"). The wavy maroon backdrop,
// glass-style card, shield/lock glyphs and text layout are drawn with plain GDI+ so the
// result matches the mockup pixel-for-pixel, since no stock ReaLTaiizor skin ships with
// that exact translucent/maroon look out of the box.
//
// Property names on ReaLTaiizor controls occasionally shift between package versions -
// if MaterialTextBox/MaterialButton don't expose a member used below (e.g. Hint, Density,
// Type), check the installed version's IntelliSense and rename accordingly.
// ==========================================================================================

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using ReaLTaiizor.Controls;

namespace LabSync
{
    // ---------------------------------------------------------------------
    // Program entry point
    // ---------------------------------------------------------------------
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LoginForm());
        }
    }

    // ---------------------------------------------------------------------
    // A Panel that clips itself to a rounded-rectangle region and can draw
    // a soft border. Used for the login card and the white input pill.
    // ---------------------------------------------------------------------
    public class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; } = 14;
        public Color BorderColor { get; set; } = Color.Transparent;
        public int BorderThickness { get; set; } = 1;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                      ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = RoundedRect(rect, CornerRadius))
            {
                Region = new Region(path);
                using (var fill = new SolidBrush(BackColor))
                    e.Graphics.FillPath(fill, path);

                if (BorderColor != Color.Transparent && BorderThickness > 0)
                    using (var pen = new Pen(BorderColor, BorderThickness))
                        e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }
    }

    // ---------------------------------------------------------------------
    // Main login form
    // ---------------------------------------------------------------------
    public class LoginForm : Form
    {
        // Palette pulled from the mockup
        private static readonly Color ColBgTop = Color.FromArgb(255, 40, 8, 14);
        private static readonly Color ColBgBottom = Color.FromArgb(255, 18, 3, 6);
        private static readonly Color ColCard = Color.FromArgb(235, 46, 10, 16);
        private static readonly Color ColCardBorder = Color.FromArgb(255, 90, 24, 32);
        private static readonly Color ColAccent = Color.FromArgb(255, 122, 20, 30);
        private static readonly Color ColAccentDark = Color.FromArgb(255, 96, 14, 22);
        private static readonly Color ColMuted = Color.FromArgb(255, 205, 170, 175);
        private static readonly Color ColWhite = Color.White;

        private PictureBox backgroundBox;
        private RoundedPanel cardPanel;
        private RoundedPanel inputPill;
        private MaterialTextBox accessKeyBox;
        private MaterialButton submitButton;
        private MaterialButton adminButton;

        public LoginForm()
        {
            Text = "LabSync - Laboratory Access System";
            ClientSize = new Size(1456, 1082);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.Black;
            DoubleBuffered = true;

            BuildBackground();
            BuildHeader();
            BuildCard();
            BuildFooter();

            // Simple way to let the user drag/close a borderless window
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) NativeDrag(); };
            var closeHint = new Label
            {
                Text = "✕",
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 12F),
                AutoSize = true,
                Location = new Point(ClientSize.Width - 40, 14),
                Cursor = Cursors.Hand
            };
            closeHint.Click += (s, e) => Close();
            Controls.Add(closeHint);
            closeHint.BringToFront();
        }

        // Lets you drag the borderless window by its background
        private void NativeDrag()
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private static class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern int SendMessage(IntPtr hWnd, int wMsg, int wParam, int lParam);
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool ReleaseCapture();
        }

        // -------------------------------------------------------------
        // Background: bg.png stretched to fill, drawn behind everything
        // -------------------------------------------------------------
        private void BuildBackground()
        {
            backgroundBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.StretchImage
            };

            try
            {
                backgroundBox.Image = Image.FromFile("bg.png");
            }
            catch
            {
                // Fallback gradient if bg.png isn't found next to the executable
                var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
                using (var g = Graphics.FromImage(bmp))
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, bmp.Width, bmp.Height), ColBgTop, ColBgBottom, 60f))
                {
                    g.FillRectangle(brush, 0, 0, bmp.Width, bmp.Height);
                }
                backgroundBox.Image = bmp;
            }

            Controls.Add(backgroundBox);
        }

        // -------------------------------------------------------------
        // Shield/lock logo + "LABSYNC" title + subtitle + divider
        // -------------------------------------------------------------
        private void BuildHeader()
        {
            var shield = new ShieldIcon
            {
                Size = new Size(110, 110),
                Location = new Point((ClientSize.Width - 110) / 2, 150),
                BackColor = Color.Transparent
            };
            Controls.Add(shield);

            var title = new Label
            {
                Text = "LABSYNC",
                Font = new Font("Segoe UI", 40F, FontStyle.Bold),
                ForeColor = ColWhite,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            Controls.Add(title);
            title.Location = new Point((ClientSize.Width - title.PreferredWidth) / 2, 275);

            var subtitle = new Label
            {
                Text = LetterSpace("LABORATORY ACCESS SYSTEM", 4),
                Font = new Font("Segoe UI", 12F),
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            Controls.Add(subtitle);
            subtitle.Location = new Point((ClientSize.Width - subtitle.PreferredWidth) / 2, 358);

            // small divider with a tiny shield glyph in the middle
            int dividerY = 400;
            int dividerWidth = 160;
            int cx = ClientSize.Width / 2;

            var leftLine = new Panel { BackColor = ColAccent, Size = new Size(dividerWidth, 1) };
            leftLine.Location = new Point(cx - dividerWidth - 14, dividerY);
            var rightLine = new Panel { BackColor = ColAccent, Size = new Size(dividerWidth, 1) };
            rightLine.Location = new Point(cx + 14, dividerY);
            Controls.Add(leftLine);
            Controls.Add(rightLine);

            var miniShield = new Label
            {
                Text = "\uD83D\uDEE1", // shield emoji glyph as a lightweight stand-in icon
                Font = new Font("Segoe UI Emoji", 11F),
                ForeColor = ColAccent,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(cx - 8, dividerY - 10)
            };
            Controls.Add(miniShield);
        }

        // -------------------------------------------------------------
        // Center card: "STUDENT ACCESS" header, key input, instructions
        // -------------------------------------------------------------
        private void BuildCard()
        {
            int cardWidth = 650;
            int cardHeight = 397;
            int cardX = (ClientSize.Width - cardWidth) / 2;
            int cardY = 433;

            cardPanel = new RoundedPanel
            {
                Size = new Size(cardWidth, cardHeight),
                Location = new Point(cardX, cardY),
                BackColor = ColCard,
                BorderColor = ColCardBorder,
                CornerRadius = 16
            };
            Controls.Add(cardPanel);

            // --- header row: lock glyph + "STUDENT ACCESS" ---
            var lockGlyph = new Label
            {
                Text = "\uD83D\uDD12",
                Font = new Font("Segoe UI Emoji", 16F),
                ForeColor = ColWhite,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            var headerText = new Label
            {
                Text = "STUDENT ACCESS",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = ColWhite,
                BackColor = Color.Transparent,
                AutoSize = true
            };

            int headerWidth = 32 + headerText.PreferredWidth;
            int headerX = (cardWidth - headerWidth) / 2;
            lockGlyph.Location = new Point(headerX, 55);
            headerText.Location = new Point(headerX + 34, 58);
            cardPanel.Controls.Add(lockGlyph);
            cardPanel.Controls.Add(headerText);

            // --- subtitle ---
            var cardSubtitle = new Label
            {
                Text = "Enter your access key to unlock this computer",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            cardPanel.Controls.Add(cardSubtitle);
            cardSubtitle.Location = new Point((cardWidth - cardSubtitle.PreferredWidth) / 2, 100);

            // --- input pill (white rounded rect) with key icon, textbox, arrow button ---
            int pillWidth = 555;
            int pillHeight = 60;
            int pillX = (cardWidth - pillWidth) / 2;
            int pillY = 160;

            inputPill = new RoundedPanel
            {
                Size = new Size(pillWidth, pillHeight),
                Location = new Point(pillX, pillY),
                BackColor = ColWhite,
                CornerRadius = 10
            };
            cardPanel.Controls.Add(inputPill);

            var keyGlyph = new Label
            {
                Text = "\uD83D\uDD11",
                Font = new Font("Segoe UI Emoji", 13F),
                ForeColor = ColAccent,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(18, 18)
            };
            inputPill.Controls.Add(keyGlyph);

            var separator = new Panel
            {
                BackColor = Color.FromArgb(220, 220, 220),
                Size = new Size(1, 30),
                Location = new Point(50, 15)
            };
            inputPill.Controls.Add(separator);

            // ReaLTaiizor Material text box, borderless, dropped into the white pill
            accessKeyBox = new MaterialTextBox
            {
                Hint = "Enter Student Access Key",
                Location = new Point(64, 12),
                Size = new Size(pillWidth - 64 - 70, pillHeight - 20),
                BackColor = ColWhite,
                UseAccent = false
            };
            inputPill.Controls.Add(accessKeyBox);

            // Arrow "submit" button, ReaLTaiizor Material button, dark maroon, docked right
            submitButton = new MaterialButton
            {
                Text = "→",
                Size = new Size(70, pillHeight),
                Location = new Point(pillWidth - 70, 0),
                UseAccentColor = true,
                Type = MaterialButton.MaterialButtonType.Contained
            };
            submitButton.Click += (s, e) => SubmitAccessKey();
            inputPill.Controls.Add(submitButton);

            // --- divider ---
            var innerDivider = new Panel
            {
                BackColor = Color.FromArgb(60, 255, 255, 255),
                Size = new Size(pillWidth, 1),
                Location = new Point(pillX, 250)
            };
            cardPanel.Controls.Add(innerDivider);

            // --- instructions (two centered lines) ---
            var line1 = new Label
            {
                Text = "Please enter the access key provided by your instructor",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            var line2 = new Label
            {
                Text = "to access the laboratory computer.",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                AutoSize = true
            };
            cardPanel.Controls.Add(line1);
            cardPanel.Controls.Add(line2);
            line1.Location = new Point((cardWidth - line1.PreferredWidth) / 2, 278);
            line2.Location = new Point((cardWidth - line2.PreferredWidth) / 2, 300);
        }

        // -------------------------------------------------------------
        // Footer: bottom-left brand mark, bottom-right admin sign-in
        // -------------------------------------------------------------
        private void BuildFooter()
        {
            var footerShield = new ShieldIcon
            {
                Size = new Size(44, 44),
                Location = new Point(30, 1000),
                BackColor = Color.Transparent
            };
            Controls.Add(footerShield);

            var footerTitle = new Label
            {
                Text = "LABSYNC",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = ColWhite,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(84, 1002)
            };
            var footerTag = new Label
            {
                Text = LetterSpace("SECURE. ACCESS. LEARN.", 1),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = ColMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(84, 1027)
            };
            Controls.Add(footerTitle);
            Controls.Add(footerTag);

            // "SIGN IN ADMIN" pill button, bottom-right
            var adminPanel = new RoundedPanel
            {
                Size = new Size(278, 62),
                Location = new Point(ClientSize.Width - 278 - 30, 985),
                BackColor = ColCard,
                BorderColor = ColCardBorder,
                CornerRadius = 12
            };
            Controls.Add(adminPanel);

            var personGlyph = new Label
            {
                Text = "\uD83D\uDC64",
                Font = new Font("Segoe UI Emoji", 13F),
                ForeColor = ColWhite,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 20)
            };
            adminPanel.Controls.Add(personGlyph);

            adminButton = new MaterialButton
            {
                Text = "SIGN IN ADMIN",
                Size = new Size(190, 40),
                Location = new Point(68, 11),
                UseAccentColor = true,
                Type = MaterialButton.MaterialButtonType.Text
            };
            adminButton.Click += (s, e) => OpenAdminSignIn();
            adminPanel.Controls.Add(adminButton);
        }

        // -------------------------------------------------------------
        // Handlers — wire these up to your actual auth logic
        // -------------------------------------------------------------
        private void SubmitAccessKey()
        {
            string key = accessKeyBox.Text?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                MessageBox.Show(this, "Please enter your student access key.",
                    "LabSync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // TODO: validate the key against your backend / local store
            MessageBox.Show(this, $"Validating access key: {key}", "LabSync");
        }

        private void OpenAdminSignIn()
        {
            // TODO: open the admin sign-in dialog/form
            MessageBox.Show(this, "Open admin sign-in.", "LabSync");
        }

        // Adds tracking-style letter spacing since WinForms Labels have none built in
        private static string LetterSpace(string text, int spaces)
        {
            string gap = new string(' ', spaces);
            return string.Join(gap, text.ToCharArray().Select(c => c.ToString()));
        }
    }

    // ---------------------------------------------------------------------
    // Lightweight GDI+ shield-with-padlock icon, drawn to match the logo
    // mark in the mockup (no external image required).
    // ---------------------------------------------------------------------
    public class ShieldIcon : Control
    {
        public Color ShieldColor { get; set; } = Color.White;

        public ShieldIcon()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                      ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Width, h = Height;

            using (var shieldPath = new GraphicsPath())
            {
                shieldPath.AddLines(new[]
                {
                    new PointF(w * 0.5f, 0),
                    new PointF(w * 0.95f, h * 0.18f),
                    new PointF(w * 0.95f, h * 0.55f),
                    new PointF(w * 0.5f, h),
                    new PointF(w * 0.05f, h * 0.55f),
                    new PointF(w * 0.05f, h * 0.18f),
                });
                shieldPath.CloseFigure();

                using (var pen = new Pen(ShieldColor, 3f))
                    g.DrawPath(pen, shieldPath);
            }

            // padlock body
            float lockW = w * 0.34f, lockH = h * 0.28f;
            float lockX = (w - lockW) / 2f, lockY = h * 0.5f;
            using (var lockBrush = new SolidBrush(ShieldColor))
                g.FillRectangle(lockBrush, lockX, lockY, lockW, lockH);

            // padlock shackle
            float shackleW = lockW * 0.6f;
            var shackleRect = new RectangleF(lockX + (lockW - shackleW) / 2f, lockY - shackleW * 0.55f, shackleW, shackleW);
            using (var pen = new Pen(ShieldColor, 3f))
                g.DrawArc(pen, shackleRect, 180, 180);
        }
    }
}
