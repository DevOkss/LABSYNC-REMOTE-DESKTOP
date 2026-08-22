using System;
using System.IO;

namespace labsync_desktop
{
    /// <summary>
    /// Persists the local admin unlock hash (salt:hex) and a pending-sync flag so a
    /// password set while offline is pushed to the server when the agent reconnects.
    /// Falls back to the App.config hash when no local value exists.
    /// </summary>
    public static class AdminCredentialStore
    {
        private static readonly string Dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC");

        private static readonly string HashPath = System.IO.Path.Combine(Dir, "admin-hash");
        private static readonly string PendingPath = System.IO.Path.Combine(Dir, "admin-hash-pending");

        public static string LoadHash()
        {
            try
            {
                if (File.Exists(HashPath))
                {
                    var value = File.ReadAllText(HashPath).Trim();
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }
            }
            catch
            {
                // Fall through to App.config.
            }
            return AgentConfig.OfflineAdminHash;
        }

        public static void SaveHash(string hash, bool pending)
        {
            try
            {
                if (!Directory.Exists(Dir))
                {
                    Directory.CreateDirectory(Dir);
                }
                File.WriteAllText(HashPath, hash ?? string.Empty);

                if (pending)
                {
                    File.WriteAllText(PendingPath, "1");
                }
                else if (File.Exists(PendingPath))
                {
                    File.Delete(PendingPath);
                }
            }
            catch
            {
                // Best-effort persistence.
            }
        }

        public static bool IsPending()
        {
            try
            {
                return File.Exists(PendingPath);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// True when an admin password has been set on this PC via the dashboard
        /// (a local hash file exists and is non-empty). Used to gate agent startup.
        /// </summary>
        public static bool HasLocalHash()
        {
            try
            {
                return File.Exists(HashPath) && !string.IsNullOrWhiteSpace(File.ReadAllText(HashPath));
            }
            catch
            {
                return false;
            }
        }
    }
}
