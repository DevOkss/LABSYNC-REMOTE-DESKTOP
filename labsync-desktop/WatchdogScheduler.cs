using System;
using System.Diagnostics;

namespace labsync_desktop
{
    /// <summary>
    /// Registers a per-user scheduled task that periodically runs the watchdog in
    /// one-shot mode, so even if both the agent and the persistent watchdog are
    /// killed, the agent is brought back within a few minutes.
    /// </summary>
    public static class WatchdogScheduler
    {
        public const string TaskName = "LabSync Watchdog";

        /// <summary>Creates/updates the scheduled watchdog task (idempotent).</summary>
        public static void EnsureTaskExists()
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exe))
                {
                    return;
                }

                var arguments =
                    "/Create /TN \"" + TaskName + "\"" +
                    " /TR \"\\\"" + exe + "\\\" --watchdog --once\"" +
                    " /SC MINUTE /MO 5 /F /IT /RL LIMITED";

                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                using (var proc = Process.Start(psi))
                {
                    proc?.WaitForExit(15000);
                }
            }
            catch
            {
                // Best effort; the mutual watchdog still provides protection.
            }
        }
    }
}
