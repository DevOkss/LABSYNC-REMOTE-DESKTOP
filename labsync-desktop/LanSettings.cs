using System;
using Newtonsoft.Json;

namespace labsync_desktop
{
    public class LanSettings
    {
        public const int DefaultPort = 45873;
        public const string RoleOff = "off";
        public const string RoleClient = "client";

        public string Role { get; set; } = RoleOff;
        public string HostAddress { get; set; } = string.Empty;
        public int Port { get; set; } = DefaultPort;
        public string SecretProtected { get; set; } = string.Empty;

        [JsonIgnore]
        public string Secret { get; set; } = string.Empty;

        [JsonIgnore]
        public bool IsClient => string.Equals(Role, RoleClient, StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public bool IsEnabled => IsClient;

        public void Normalize()
        {
            Role = (Role ?? RoleOff).Trim().ToLowerInvariant();
            if (Role != RoleClient)
            {
                Role = RoleOff;
            }

            HostAddress = (HostAddress ?? string.Empty).Trim();
            if (Port < 1 || Port > 65535)
            {
                Port = DefaultPort;
            }
        }
    }
}
