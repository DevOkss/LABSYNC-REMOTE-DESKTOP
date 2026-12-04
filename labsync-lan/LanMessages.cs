using System;
using System.Linq;

namespace labsync_lan
{
    public static class LanMessageType
    {
        public const string Hello = "hello";
        public const string Welcome = "welcome";
        public const string Status = "status";
        public const string Command = "command";
        public const string Result = "result";
        public const string Ping = "ping";
        public const string Pong = "pong";
    }

    public class LanMessage
    {
        public string Type { get; set; }
        public string ClientId { get; set; }
        public string Hostname { get; set; }
        public string LaboratoryCode { get; set; }
        public int? UnitNumber { get; set; }
        public string Version { get; set; }
        public string LockState { get; set; }
        public string AgentStatus { get; set; }
        public string CommandId { get; set; }
        public string CommandType { get; set; }
        public string Payload { get; set; }
        public string Status { get; set; }
        public string Result { get; set; }
        public string Message { get; set; }
        public DateTime SentUtc { get; set; }
    }

    public class LanCommandResult
    {
        public string CommandId { get; set; }
        public string CommandType { get; set; }
        public string TargetId { get; set; }
        public string TargetName { get; set; }
        public string Status { get; set; }
        public string Result { get; set; }
        public DateTime AtUtc { get; set; } = DateTime.UtcNow;

        public static LanCommandResult Completed(string type, string result)
        {
            return new LanCommandResult { CommandType = type, Status = "completed", Result = result };
        }

        public static LanCommandResult Failed(string type, string result)
        {
            return new LanCommandResult { CommandType = type, Status = "failed", Result = result };
        }
    }

    public class LanClientInfo
    {
        public string ClientId { get; set; }
        public string Hostname { get; set; }
        public string LaboratoryCode { get; set; }
        public int? UnitNumber { get; set; }
        public string Version { get; set; }
        public string LockState { get; set; }
        public string AgentStatus { get; set; }
        public DateTime ConnectedUtc { get; set; }
        public DateTime LastSeenUtc { get; set; }

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(LaboratoryCode) && UnitNumber.HasValue)
                {
                    return LaboratoryCode + " PC" + UnitNumber.Value.ToString("00");
                }
                if (!string.IsNullOrWhiteSpace(Hostname))
                {
                    return Hostname;
                }
                return ClientId ?? "Unknown PC";
            }
        }

        public string Detail
        {
            get
            {
                var parts = new[]
                {
                    Hostname,
                    AgentStatus,
                    LockState,
                    Version,
                };
                return string.Join(" | ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
            }
        }
    }

    public class LanBulkResult
    {
        public int Sent { get; set; }
        public int Failed { get; set; }
        public string Message { get; set; }
    }
}
