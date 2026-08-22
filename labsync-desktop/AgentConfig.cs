using System;
using System.Configuration;
using System.Text.RegularExpressions;

namespace labsync_desktop
{
    /// <summary>
    /// Reads agent configuration and derives the device identity from the hostname.
    /// Hostnames follow the pattern {LABORATORY_CODE}-PC{UNIT}, e.g. LAB2-PC07.
    /// </summary>
    public static class AgentConfig
    {
        public static string ServerBaseUrl => Get("ServerBaseUrl", "https://labsync.devokss.online").TrimEnd('/');

        public static string ReverbHost => Get("ReverbHost", "labsync.devokss.online");

        public static int ReverbPort => int.Parse(Get("ReverbPort", "443"));

        public static string ReverbScheme => Get("ReverbScheme", "wss");

        public static string ReverbAppKey => Get("ReverbAppKey", "a7f3c9e21b8d4605f3a2");

        public static int HeartbeatIntervalSeconds => int.Parse(Get("HeartbeatIntervalSeconds", "15"));

        public static string AgentVersion => Get("AgentVersion", "1.0.0");

        public static string LaboratoryCodeOverride => Get("LaboratoryCodeOverride", "");

        public static string UnitNumberOverride => Get("UnitNumberOverride", "");

        /// <summary>
        /// Salted SHA-256 hash of the emergency admin credential, formatted as
        /// salt:hex. Leave empty to disable offline emergency unlock.
        /// </summary>
        public static string OfflineAdminHash => Get("OfflineAdminHash", "");

        public static string DeviceIdentifier => Environment.MachineName;

        /// <summary>
        /// Parses the hostname to extract the laboratory code and unit number.
        /// Returns false when the hostname does not match the LAB-PC## pattern.
        /// </summary>
        public static bool TryParseIdentity(out string laboratoryCode, out int unitNumber)
        {
            laboratoryCode = null;
            unitNumber = 0;

            if (!string.IsNullOrWhiteSpace(LaboratoryCodeOverride))
            {
                laboratoryCode = LaboratoryCodeOverride.Trim();
            }

            if (int.TryParse(UnitNumberOverride, out var overriddenUnit) && overriddenUnit > 0)
            {
                unitNumber = overriddenUnit;
            }

            if (!string.IsNullOrWhiteSpace(laboratoryCode) && unitNumber > 0)
            {
                return true;
            }

            var match = Regex.Match(DeviceIdentifier.Trim(), @"^(?<lab>.+?)-PC(?<unit>\d+)$", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return false;
            }

            if (laboratoryCode == null)
            {
                laboratoryCode = match.Groups["lab"].Value.ToUpperInvariant();
            }
            unitNumber = int.Parse(match.Groups["unit"].Value);

            return laboratoryCode.Length > 0 && unitNumber > 0;
        }

        private static string Get(string key, string fallback)
        {
            try
            {
                return ConfigurationManager.AppSettings[key] ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
