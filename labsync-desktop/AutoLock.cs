using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace labsync_desktop
{
    /// <summary>
    /// Auto-lock-on-inactivity: persists the idle timeout (minutes) and measures
    /// how long the user has been inactive via GetLastInputInfo.
    /// File is primary store; HKCU\Software\LabSync\AutoLockMinutes is registry fallback
    /// for Deep Freeze / profile-wipe scenarios. Writes are atomic via tmp file.
    /// </summary>
    public static class AutoLock
    {
        private static readonly string Path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            "auto-lock-minutes");

        private const string RegistryKeyPath = @"Software\LabSync";
        private const string RegistryValueName = "AutoLockMinutes";

        private static readonly string ErrorLogPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC", "error.log");

        private static int Clamp(int v)
        {
            if (v < 0) return 0;
            if (v > 180) return 180;
            return v;
        }

        private static void EnsureDir()
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(Path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private static int ReadRegistryMinutes()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath))
                {
                    var raw = key?.GetValue(RegistryValueName);
                    if (raw == null) return -1;
                    if (raw is int i) return Clamp(i);
                    if (int.TryParse(raw.ToString().Trim(), out var parsed)) return Clamp(parsed);
                    return -1;
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
                return -1;
            }
        }

        private static void WriteRegistryMinutes(int minutes)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath))
                {
                    key?.SetValue(RegistryValueName, Clamp(minutes), RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private static void LogError(Exception ex)
        {
            try
            {
                try
                {
                    var logDir = System.IO.Path.GetDirectoryName(ErrorLogPath);
                    if (!string.IsNullOrEmpty(logDir) && !Directory.Exists(logDir))
                        Directory.CreateDirectory(logDir);
                }
                catch { /* best effort */ }
                File.AppendAllText(ErrorLogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] AutoLock: {ex}{Environment.NewLine}");
            }
            catch
            {
                // Best effort.
            }
        }

        /// <summary>Idle timeout in minutes (0 = disabled).</summary>
        public static int Minutes
        {
            get
            {
                // Prefer file; fallback to registry.
                try
                {
                    if (File.Exists(Path))
                    {
                        var text = File.ReadAllText(Path).Trim();
                        if (int.TryParse(text, out var minutes))
                        {
                            return Clamp(minutes);
                        }
                        // Corrupt file — log and try registry before returning 0.
                        LogError(new InvalidDataException($"AutoLock file corrupt: '{text}' at {Path}"));
                    }
                }
                catch (Exception ex)
                {
                    LogError(ex);
                }

                var reg = ReadRegistryMinutes();
                if (reg >= 0)
                {
                    // Self-heal file from registry.
                    try
                    {
                        EnsureDir();
                        var tmp = Path + ".tmp";
                        File.WriteAllText(tmp, reg.ToString());
                        if (File.Exists(Path)) File.Delete(Path);
                        File.Move(tmp, Path);
                    }
                    catch (Exception ex)
                    {
                        LogError(ex);
                    }
                    return reg;
                }

                return 0;
            }
            set
            {
                var clamped = Clamp(value);
                // Atomic file write via tmp.
                try
                {
                    EnsureDir();
                    var tmp = Path + ".tmp";
                    File.WriteAllText(tmp, clamped.ToString());
                    // Move atomically — delete dest first on Windows.
                    if (File.Exists(Path))
                    {
                        try { File.Delete(Path); } catch (Exception ex) { LogError(ex); }
                    }
                    File.Move(tmp, Path);
                }
                catch (Exception ex)
                {
                    LogError(ex);
                }
                // Always mirror to registry.
                WriteRegistryMinutes(clamped);
            }
        }

        /// <summary>Seconds since the last user input (keyboard/mouse).</summary>
        public static int IdleSeconds()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            return GetLastInputInfo(ref info)
                ? (int)((uint)Environment.TickCount - info.dwTime) / 1000
                : 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    }
}
