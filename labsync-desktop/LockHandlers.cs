using System;
using System.Threading.Tasks;

namespace labsync_desktop
{
    /// <summary>
    /// Wires the lock screen's unlock actions once at startup, independently of
    /// the AgentWorker, so the lock overlay always works (offline, unregistered,
    /// or with the agent window hidden in the tray).
    /// </summary>
    internal static class LockHandlers
    {
        public static void Install()
        {
            LockScreen.AccessCodeSubmitted += ValidateCodeAsync;
            LockScreen.AdminUnlockRequested += AdminUnlock;
        }

        private static async Task<bool> ValidateCodeAsync(string code)
        {
            var worker = AgentWorker.Current;
            if (worker == null)
            {
                LockScreen.ShowMessage("Agent is not connected. Ask a lab administrator to unlock this PC.", true);
                return false;
            }
            return await worker.ValidateAccessCodeAsync(code);
        }

        private static bool AdminUnlock(string ignored)
        {
            var ok = OfflineUnlock.Attempt(LockScreen.Current);
            if (ok)
            {
                AgentWorker.Current?.NotifyUnlocked();
            }
            return ok;
        }
    }
}
