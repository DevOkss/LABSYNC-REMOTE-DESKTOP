using System;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace labsync_desktop
{
    /// <summary>
    /// Emergency offline administrative unlock.
    ///
    /// The administrator's credential is never stored in plaintext. Only a
    /// salted SHA-256 hash is placed in the agent configuration at install
    /// time. When the server is unreachable, an authorised administrator may
    /// unlock the PC locally by entering the credential that matches the
    /// stored hash.
    /// </summary>
    public static class OfflineUnlock
    {
        private const int MaxAttempts = 5;

        /// <summary>
        /// Prompts for the emergency credential and verifies it against the
        /// configured hash. Returns true when unlocked successfully.
        /// </summary>
        public static bool Attempt()
        {
            var hash = AgentConfig.OfflineAdminHash;
            if (string.IsNullOrWhiteSpace(hash))
            {
                MessageBox.Show(
                    "Offline emergency unlock is not configured on this PC.",
                    "LABSYNC",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return false;
            }

            for (var attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                using (var prompt = new OfflineUnlockPrompt())
                {
                    if (prompt.ShowDialog() != DialogResult.OK)
                    {
                        return false;
                    }

                    if (Verify(prompt.Credential, hash))
                    {
                        LockScreen.CloseOverlay();
                        return true;
                    }

                    if (attempt < MaxAttempts)
                    {
                        MessageBox.Show(
                            "Incorrect emergency credential. Attempts remaining: " + (MaxAttempts - attempt),
                            "LABSYNC",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                    else
                    {
                        MessageBox.Show(
                            "Too many failed attempts. Emergency unlock disabled for this session.",
                            "LABSYNC",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Verifies the supplied credential against the stored salted hash.
        /// </summary>
        public static bool Verify(string credential, string storedHash)
        {
            if (string.IsNullOrEmpty(credential) || string.IsNullOrEmpty(storedHash))
            {
                return false;
            }

            var salt = storedHash.Split(':')[0];
            var computed = HashWithSalt(credential, salt);
            return SlowEquals(computed, storedHash);
        }

        private static string HashWithSalt(string credential, string salt)
        {
            var salted = salt + credential;
            var bytes = SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(salted));
            var sb = new StringBuilder();
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return salt + ":" + sb.ToString();
        }

        private static bool SlowEquals(string a, string b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}