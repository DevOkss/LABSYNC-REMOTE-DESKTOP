using System;
using System.IO;
using System.Text;

namespace labsync_desktop
{
    public static class LanAuditLog
    {
        private static readonly object Sync = new object();

        private static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC", "lan-audit.log");

        public static string FilePath => Path;

        public static void Write(string actor, string action, string target, string result)
        {
            try
            {
                var line = string.Format(
                    "[{0:yyyy-MM-dd HH:mm:ss}] actor={1} action={2} target={3} result={4}{5}",
                    DateTime.Now,
                    Clean(actor),
                    Clean(action),
                    Clean(target),
                    Clean(result),
                    Environment.NewLine);

                lock (Sync)
                {
                    var dir = System.IO.Path.GetDirectoryName(Path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.AppendAllText(Path, line, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "-";
            }
            return value.Replace("\r", " ").Replace("\n", " ");
        }
    }
}
