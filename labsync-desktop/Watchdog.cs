using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Threading;

namespace labsync_desktop
{
    /// <summary>
    /// Self-healing watchdog. Runs in the same exe in "--watchdog" mode and
    /// restarts the main agent (the tray app) if it was killed, so a student
    /// cannot stop the lock protection by killing the process.
    ///
    /// The agent and a persistent watchdog watch each other; a scheduled task
    /// additionally runs "--watchdog --once" every few minutes so even killing
    /// both processes is recovered.
    /// </summary>
    public static class Watchdog
    {
        public const string AgentMutexName = "Local\\LabSyncAgentMutex";
        public const string WatchdogMutexName = "Local\\LabSyncWatchdogMutex";
        private static readonly int CheckIntervalSeconds = 30;

        private static readonly string StopFlagPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            "agent-stop");

        private static string AgentExePath =>
            Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;

        /// <summary>
        /// Watchdog entry point. In "once" mode it performs a single check and
        /// exits (used by the scheduled task); otherwise it loops.
        /// </summary>
        public static void Run(bool once)
        {
            if (once)
            {
                RunOnceCheck();
                return;
            }

            using (var mutex = new Mutex(true, WatchdogMutexName, out var created))
            {
                if (!created)
                {
                    return; // Another persistent watchdog is already running.
                }

                while (true)
                {
                    if (IsStopRequested())
                    {
                        break;
                    }

                    if (!IsAgentRunning())
                    {
                        StartAgent();
                    }

                    Thread.Sleep(TimeSpan.FromSeconds(CheckIntervalSeconds));
                }
            }
        }

        private static void RunOnceCheck()
        {
            if (IsStopRequested())
            {
                return;
            }

            if (!IsAgentRunning())
            {
                StartAgent();
            }
        }

        /// <summary>Ensures a persistent watchdog process is running.</summary>
        public static void EnsureWatchdogRunning()
        {
            if (IsWatchdogRunning())
            {
                return;
            }

            try
            {
                StartProcess("--watchdog");
            }
            catch
            {
                // Best effort.
            }
        }

        /// <summary>Stops the persistent watchdog (used on an authenticated exit).</summary>
        public static void StopWatchdog()
        {
            try
            {
                foreach (var p in GetProcesses())
                {
                    if (p.Id == Process.GetCurrentProcess().Id)
                    {
                        continue;
                    }
                    if (GetCommandLine(p.Id).IndexOf("--watchdog", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        p.Kill();
                    }
                }
            }
            catch
            {
                // Best effort.
            }
        }

        public static bool IsStopRequested()
        {
            try
            {
                return File.Exists(StopFlagPath);
            }
            catch
            {
                return false;
            }
        }

        public static void SetStopFlag()
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(StopFlagPath);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(StopFlagPath, "1");
            }
            catch
            {
                // Best effort.
            }
        }

        public static void ClearStopFlag()
        {
            try
            {
                if (File.Exists(StopFlagPath))
                {
                    File.Delete(StopFlagPath);
                }
            }
            catch
            {
                // Best effort.
            }
        }

        private static void StartAgent()
        {
            try
            {
                StartProcess("--autostart");
            }
            catch
            {
                // Best effort.
            }
        }

        private static void StartProcess(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = AgentExePath,
                Arguments = arguments,
                UseShellExecute = true,
            };
            Process.Start(psi);
        }

        /// <summary>True when the main agent (a non-watchdog instance) is running.</summary>
        private static bool IsAgentRunning()
        {
            foreach (var p in GetProcesses())
            {
                if (p.Id == Process.GetCurrentProcess().Id)
                {
                    continue;
                }
                if (GetCommandLine(p.Id).IndexOf("--watchdog", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsWatchdogRunning()
        {
            foreach (var p in GetProcesses())
            {
                if (p.Id == Process.GetCurrentProcess().Id)
                {
                    continue;
                }
                if (GetCommandLine(p.Id).IndexOf("--watchdog", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static Process[] GetProcesses()
        {
            try
            {
                return Process.GetProcessesByName("labsync-desktop");
            }
            catch
            {
                return new Process[0];
            }
        }

        private static string GetCommandLine(int pid)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT CommandLine FROM Win32_Process WHERE ProcessId = " + pid))
                {
                    foreach (var o in searcher.Get())
                    {
                        var cmd = o["CommandLine"]?.ToString();
                        if (!string.IsNullOrEmpty(cmd))
                        {
                            return cmd;
                        }
                    }
                }
            }
            catch
            {
                // Fall through.
            }
            return string.Empty;
        }
    }
}
