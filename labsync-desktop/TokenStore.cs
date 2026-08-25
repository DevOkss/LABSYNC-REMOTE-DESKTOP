using System;
using System.IO;

namespace labsync_desktop
{
    /// <summary>
    /// Persists the device token and device identifier so the agent can
    /// authenticate on restart.
    /// </summary>
    public static class TokenStore
    {
        private static readonly string Dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC");

        private static readonly string TokenPath = System.IO.Path.Combine(Dir, "device-token");
        private static readonly string IdentifierPath = System.IO.Path.Combine(Dir, "device-identifier");

        private static void EnsureDir()
        {
            if (!System.IO.Directory.Exists(Dir))
            {
                System.IO.Directory.CreateDirectory(Dir);
            }
        }

        public static void Save(string token)
        {
            try
            {
                EnsureDir();
                System.IO.File.WriteAllText(TokenPath, token ?? string.Empty);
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
                return System.IO.File.Exists(TokenPath) ? System.IO.File.ReadAllText(TokenPath).Trim() : null;
            }
            catch
            {
                return null;
            }
        }

        public static void SaveIdentifier(string identifier)
        {
            try
            {
                EnsureDir();
                System.IO.File.WriteAllText(IdentifierPath, identifier ?? string.Empty);
            }
            catch
            {
                // Best-effort.
            }
        }

        public static string LoadIdentifier()
        {
            try
            {
                return System.IO.File.Exists(IdentifierPath) ? System.IO.File.ReadAllText(IdentifierPath).Trim() : null;
            }
            catch
            {
                return null;
            }
        }

        public static void Clear()
        {
            try
            {
                if (System.IO.File.Exists(TokenPath))
                {
                    System.IO.File.Delete(TokenPath);
                }
                if (System.IO.File.Exists(IdentifierPath))
                {
                    System.IO.File.Delete(IdentifierPath);
                }
            }
            catch
            {
                // Best-effort.
            }
        }
    }
}