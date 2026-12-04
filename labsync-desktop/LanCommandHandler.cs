using System;
using System.Threading.Tasks;
using labsync_lan;

namespace labsync_desktop
{
    public static class LanCommandHandler
    {
        public static async Task<LanCommandResult> ExecuteAsync(string type, string payload)
        {
            var commandType = (type ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsAllowed(commandType))
            {
                LanAuditLog.Write("LAN host", commandType, Environment.MachineName, "Rejected: unsupported command.");
                return LanCommandResult.Failed(commandType, "Unsupported LAN command.");
            }

            try
            {
                var worker = AgentWorker.Current;
                LanCommandResult result;

                if (worker != null)
                {
                    result = await worker.ExecuteLanCommandAsync(commandType, payload);
                }
                else if (IsAdminCommand(commandType))
                {
                    var hash = (payload ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(hash) || hash.Length < 16 || hash.IndexOf(':') <= 0)
                    {
                        result = LanCommandResult.Failed(commandType, "Invalid admin credential payload.");
                    }
                    else
                    {
                        AdminCredentialStore.SaveHash(hash, false);
                        result = LanCommandResult.Completed(commandType, "Admin credential updated locally.");
                    }
                }
                else
                {
                    var text = CommandExecutor.Execute(commandType, payload);
                    result = LanCommandResult.Completed(commandType, text);
                }

                LanAuditLog.Write("LAN host", commandType, Environment.MachineName,
                    result.Status + ": " + result.Result);
                return result;
            }
            catch (Exception ex)
            {
                LanAuditLog.Write("LAN host", commandType, Environment.MachineName, "Failed: " + ex.Message);
                return LanCommandResult.Failed(commandType, ex.Message);
            }
        }

        public static bool IsAllowed(string type)
        {
            return LanCommands.IsAllowed(type);
        }

        public static bool IsAdminCommand(string type)
        {
            return LanCommands.IsAdminCommand(type);
        }

        public static bool IsPowerCommand(string type)
        {
            return LanCommands.IsPowerCommand(type);
        }
    }
}
