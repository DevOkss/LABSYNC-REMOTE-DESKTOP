using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace labsync_desktop
{
    public static class LanSettingsStore
    {
        private static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC");

        private static readonly string SettingsPath = Path.Combine(Dir, "lan-settings.json");

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("LABSYNC.LAN.v1");

        public static string SettingsFilePath => SettingsPath;

        public static LanSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    return new LanSettings();
                }

                var json = File.ReadAllText(SettingsPath);
                var settings = JsonConvert.DeserializeObject<LanSettings>(json) ?? new LanSettings();
                settings.Normalize();
                settings.Secret = Unprotect(settings.SecretProtected);
                return settings;
            }
            catch
            {
                return new LanSettings();
            }
        }

        public static void Save(LanSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            settings.Normalize();
            settings.SecretProtected = Protect(settings.Secret);

            if (!Directory.Exists(Dir))
            {
                Directory.CreateDirectory(Dir);
            }

            var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
            var temp = SettingsPath + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            File.Copy(temp, SettingsPath, true);
            File.Delete(temp);
        }

        public static string GenerateSecret()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes);
        }

        public static bool TryReadSecret(string secret, out byte[] key)
        {
            key = null;
            if (string.IsNullOrWhiteSpace(secret))
            {
                return false;
            }

            try
            {
                var bytes = Convert.FromBase64String(secret.Trim());
                if (bytes.Length < 16)
                {
                    return false;
                }
                key = bytes;
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static string Protect(string secret)
        {
            if (string.IsNullOrEmpty(secret))
            {
                return string.Empty;
            }

            try
            {
                var plain = Encoding.UTF8.GetBytes(secret);
                var protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(protectedBytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string Unprotect(string protectedValue)
        {
            if (string.IsNullOrWhiteSpace(protectedValue))
            {
                return string.Empty;
            }

            try
            {
                var protectedBytes = Convert.FromBase64String(protectedValue);
                var plain = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
