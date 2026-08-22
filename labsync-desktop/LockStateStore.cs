using System;
using System.IO;

namespace labsync_desktop
{
    /// <summary>
    /// Persists whether the PC was locked so the agent can re-lock after a restart.
    /// </summary>
    public static class LockStateStore
    {
        private static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            "lockstate");

        public static void SetLocked()
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(Path);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(Path, "1");
            }
            catch
            {
                // Best-effort persistence.
            }
        }

        public static void Clear()
        {
            try
            {
                if (File.Exists(Path))
                {
                    File.Delete(Path);
                }
            }
            catch
            {
                // Best-effort persistence.
            }
        }

        public static bool WasLocked()
        {
            try
            {
                return File.Exists(Path) && File.ReadAllText(Path).Trim() == "1";
            }
            catch
            {
                return false;
            }
        }
    }
}
