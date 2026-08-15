using System;
using System.Drawing;
using System.Windows.Forms;

namespace labsync_desktop
{
    public partial class Form1 : Form
    {
        private AgentWorker _worker;
        private readonly Button _toggleButton;
        private readonly Label _statusLabel;
        private readonly Label _identityLabel;
        private readonly TextBox _logBox;
        private readonly Timer _uiTimer;
        private readonly bool _autoStart;

        public Form1(bool autoStart = false)
        {
            _autoStart = autoStart;
            Text = "LABSYNC Agent";
            ClientSize = new Size(560, 420);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);
            MinimumSize = new Size(480, 360);
            FormClosing += Form1_FormClosing;

            var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Color.FromArgb(128, 0, 0) };
            var title = new Label
            {
                Text = "LABSYNC PC Agent",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                AutoSize = true,
            };
            title.Location = new Point(16, 10);
            var subtitle = new Label
            {
                Text = "Laboratory PC monitoring agent",
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 10),
                AutoSize = true,
            };
            subtitle.Location = new Point(17, 42);
            header.Controls.Add(title);
            header.Controls.Add(subtitle);

            _statusLabel = new Label
            {
                Text = "Status: Stopped",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 0, 0),
                AutoSize = true,
            };
            _statusLabel.Location = new Point(17, 84);

            _identityLabel = new Label
            {
                Text = "Device: " + AgentConfig.DeviceIdentifier,
                ForeColor = Color.DimGray,
                AutoSize = true,
            };
            _identityLabel.Location = new Point(17, 112);

            _toggleButton = new Button
            {
                Text = "Start Agent",
                Size = new Size(140, 38),
                BackColor = Color.FromArgb(128, 0, 0),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
            };
            _toggleButton.Location = new Point(16, 144);
            _toggleButton.FlatAppearance.BorderSize = 0;
            _toggleButton.Click += ToggleButton_Click;

            _logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9),
                BackColor = Color.FromArgb(28, 28, 28),
                ForeColor = Color.FromArgb(230, 230, 230),
                Dock = DockStyle.Fill,
            };

            var logLabel = new Label
            {
                Text = "Activity log",
                AutoSize = true,
                ForeColor = Color.DimGray,
            };
            logLabel.Location = new Point(17, 190);

            var content = new Panel { Dock = DockStyle.Fill };
            content.Padding = new Padding(16);
            content.Controls.Add(_logBox);
            content.Controls.Add(logLabel);
            logLabel.BringToFront();

            Controls.Add(content);
            Controls.Add(_toggleButton);
            Controls.Add(_identityLabel);
            Controls.Add(_statusLabel);
            Controls.Add(header);
            header.BringToFront();

            _logBox.Location = new Point(16, 214);
            _logBox.Size = new Size(528, 180);

            _uiTimer = new Timer { Interval = 1000 };
            _uiTimer.Tick += (s, e) => { if (_worker != null) _statusLabel.Text = "Status: " + _worker.Status; };
            _uiTimer.Start();

            Shown += (s, e) =>
            {
                Log("Agent ready. Hostname: " + Environment.MachineName);
                if (_autoStart)
                {
                    ToggleButton_Click(_toggleButton, EventArgs.Empty);
                }
            };
        }

        private async void ToggleButton_Click(object sender, EventArgs e)
        {
            if (_worker == null)
            {
                _worker = new AgentWorker();
                _worker.Log += Log;
                _worker.StateChanged += status => SafeInvoke(() =>
                {
                    _identityLabel.Text = "Device: " + AgentConfig.DeviceIdentifier +
                        (_worker.LaboratoryCode != null ? " (" + _worker.LaboratoryCode + " unit " + _worker.UnitNumber + ")" : "");
                });

                _toggleButton.Enabled = false;
                _toggleButton.Text = "Starting...";
                try
                {
                    await _worker.StartAsync();
                    _toggleButton.Text = "Stop Agent";
                }
                catch
                {
                    _worker.Dispose();
                    _worker = null;
                    _toggleButton.Text = "Start Agent";
                }
                finally
                {
                    _toggleButton.Enabled = true;
                }
            }
            else
            {
                _toggleButton.Enabled = false;
                await _worker.StopAsync();
                _worker.Dispose();
                _worker = null;
                _toggleButton.Enabled = true;
                _toggleButton.Text = "Start Agent";
                Log("Agent stopped.");
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _uiTimer.Stop();
            _worker?.Dispose();
        }

        private void Log(string message)
        {
            SafeInvoke(() => _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"));
        }

        private void SafeInvoke(Action action)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch (InvalidOperationException)
                {
                    // Form is closing.
                }
            }
            else
            {
                action();
            }
        }
    }
}