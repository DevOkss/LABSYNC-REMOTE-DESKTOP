using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace labsync_desktop
{
    /// <summary>
    /// Executes PC commands: lock (fullscreen overlay + OS lock), unlock,
    /// restart, shutdown and info.
    /// </summary>
    public static class CommandExecutor
    {
        [DllImport("user32.dll")]
        public static extern bool LockWorkStation();

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern IntPtr FindWindow(string className, string windowName);

        private const int SW_HIDE = 0;
        private const int SW_RESTORE = 9;

        public static string Execute(string type, string payload)
        {
            switch (type?.ToLowerInvariant())
            {
                case "lock":
                    Lock(payload);
                    return "PC locked.";

                case "unlock":
                    Unlock();
                    return "PC unlocked.";

                case "restart":
                    Restart();
                    return "Restart initiated.";

                case "shutdown":
                    Shutdown();
                    return "Shutdown initiated.";

                case "info":
                    return ComposeInfo(payload);

                default:
                    return "Unknown command type.";
            }
        }

        public static void Lock(string payload)
        {
            LockScreen.Open();
            Thread.Sleep(300);
            LockWorkStation();
        }

        public static void Unlock()
        {
            LockScreen.CloseOverlay();
        }

        public static void Restart()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/r /t 5",
                CreateNoWindow = true,
                UseShellExecute = false,
            });
        }

        public static void Shutdown()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/s /t 5",
                CreateNoWindow = true,
                UseShellExecute = false,
            });
        }

        private static string ComposeInfo(string payload)
        {
            var machine = Environment.MachineName;
            var os = Environment.OSVersion.VersionString;
            var up = TimeSpan.FromMilliseconds(Environment.TickCount);
            return $"hostname={machine}; os={os}; uptime={up:hh\\:mm\\:ss}";
        }
    }
}