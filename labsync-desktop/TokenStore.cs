using System;
using System.IO;

namespace labsync_desktop
{
    /// <summary>
    /// Persists the device token so the agent can authenticate on restart.
    /// </summary>
    public static class TokenStore
    {
        private static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            "device-token");

        public static void Save(string token)
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(Path);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(Path, token ?? string.Empty);
            }
            catch
            {
                // Token persistence is best-effort; the server tolerates re-registration.
            }
        }

        public static string Load()
        {
            try
            {
                return File.Exists(Path) ? File.ReadAllText(Path).Trim() : null;
            }
            catch
            {
                return null;
            }
        }
    }
}