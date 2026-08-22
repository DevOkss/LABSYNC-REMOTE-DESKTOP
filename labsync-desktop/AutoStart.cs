using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace labsync_desktop
{
    /// <summary>
    /// Manages the "start with Windows" registry entry (HKCU Run) so the agent
    /// launches on boot with the --autostart flag.
    /// </summary>
    public static class AutoStart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "LABSYNC";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    return key?.GetValue(ValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void Enable()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    var exe = Process.GetCurrentProcess().MainModule?.FileName;
                    if (!string.IsNullOrEmpty(exe))
                    {
                        key?.SetValue(ValueName, "\"" + exe + "\" --autostart");
                    }
                }
            }
            catch
            {
                // Best-effort registration.
            }
        }

        public static void Disable()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key?.GetValue(ValueName) != null)
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch
            {
                // Best-effort removal.
            }
        }
    }
}
