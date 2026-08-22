using System;
using Microsoft.Win32;

namespace labsync_desktop
{
    /// <summary>
    /// Hardens the locked session: disables Task Manager via a per-user registry
    /// policy while locked and restores it on unlock / startup.
    /// </summary>
    public static class LockHarden
    {
        private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
        private const string ValueName = "DisableTaskMgr";

        public static void DisableTaskManager()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    key?.SetValue(ValueName, 1, RegistryValueKind.DWord);
                }
            }
            catch
            {
                // Best-effort; the lock screen still blocks Alt+F4 / close.
            }
        }

        public static void RestoreTaskManager()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, true))
                {
                    if (key?.GetValue(ValueName) != null)
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch
            {
                // Best-effort cleanup.
            }
        }
    }
}
