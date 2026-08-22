using System;
using System.IO;
using System.Runtime.InteropServices;

namespace labsync_desktop
{
    /// <summary>
    /// Auto-lock-on-inactivity: persists the idle timeout (minutes) and measures
    /// how long the user has been inactive via GetLastInputInfo.
    /// </summary>
    public static class AutoLock
    {
        private static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            "auto-lock-minutes");

        /// <summary>Idle timeout in minutes (0 = disabled).</summary>
        public static int Minutes
        {
            get
            {
                try
                {
                    return File.Exists(Path) && int.TryParse(File.ReadAllText(Path).Trim(), out var minutes)
                        ? minutes
                        : 0;
                }
                catch
                {
                    return 0;
                }
            }
            set
            {
                try
                {
                    var dir = System.IO.Path.GetDirectoryName(Path);
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(Path, value.ToString());
                }
                catch
                {
                    // Best effort.
                }
            }
        }

        /// <summary>Seconds since the last user input (keyboard/mouse).</summary>
        public static int IdleSeconds()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            return GetLastInputInfo(ref info)
                ? (int)((uint)Environment.TickCount - info.dwTime) / 1000
                : 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    }
}
