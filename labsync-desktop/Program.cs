using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace labsync_desktop
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            var isWatchdog = args.Any(a => string.Equals(a.Trim(), "--watchdog", StringComparison.OrdinalIgnoreCase));
            var isOnce = args.Any(a => string.Equals(a.Trim(), "--once", StringComparison.OrdinalIgnoreCase));
            var isSelfUpdate = args.Any(a => string.Equals(a.Trim(), "--selfupdate", StringComparison.OrdinalIgnoreCase));
            var autoStart = args.Any(a => string.Equals(a.Trim(), "--autostart", StringComparison.OrdinalIgnoreCase));

            if (isSelfUpdate)
            {
                // Format: labsync-desktop.exe --selfupdate <stagingDir> <installDir> [--autostart]
                // Runs from a temp copy of the new exe so the installed exe is not locked.
                var paths = args
                    .Where(a => !string.Equals(a.Trim(), "--selfupdate", StringComparison.OrdinalIgnoreCase)
                             && !string.Equals(a.Trim(), "--autostart", StringComparison.OrdinalIgnoreCase))
                    .Select(a => a.Trim())
                    .ToArray();

                if (paths.Length >= 2)
                {
                    Updater.SelfUpdate(paths[0], paths[1], autoStart ? "--autostart" : "");
                }
                return;
            }

            if (isWatchdog)
            {
                Watchdog.Run(once: isOnce);
                return;
            }

            LockHandlers.Install();

            // Single instance guard for the agent process.
            bool created;
            using (var mutex = new Mutex(true, Watchdog.AgentMutexName, out created))
            {
                if (!created)
                {
                    return; // Another agent instance is already running.
                }

                // The agent is running: harden the session (Task Manager stays
                // disabled until an authenticated exit) and re-arm the watchdog.
                LockHarden.DisableTaskManager();
                Watchdog.ClearStopFlag();
                Watchdog.EnsureWatchdogRunning();
                WatchdogScheduler.EnsureTaskExists();

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var form = new Form1(autoStart);
                if (autoStart)
                {
                    // Launch hidden to the tray; the Shown logic (connect / re-lock)
                    // still runs before the window is hidden.
                    form.Shown += (s, e) => form.Hide();
                }

                Application.Run(form);
            }
        }
    }
}
