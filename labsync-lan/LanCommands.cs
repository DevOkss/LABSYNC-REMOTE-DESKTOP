using System;

namespace labsync_lan
{
    public static class LanCommands
    {
        public static bool IsAllowed(string type)
        {
            switch ((type ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "lock":
                case "unlock":
                case "restart":
                case "shutdown":
                case "info":
                case "set_admin_unlock":
                case "set_admin_password":
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsAdminCommand(string type)
        {
            return string.Equals(type, "set_admin_unlock", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "set_admin_password", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPowerCommand(string type)
        {
            return string.Equals(type, "restart", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "shutdown", StringComparison.OrdinalIgnoreCase);
        }
    }
}
