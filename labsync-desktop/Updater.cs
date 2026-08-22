using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace labsync_desktop
{
    /// <summary>Metadata about a newer release fetched from GitHub.</summary>
    public class UpdateInfo
    {
        public string Version { get; set; }
        public string AssetApiUrl { get; set; }
        public string AssetName { get; set; }
        public string ReleaseNotes { get; set; }
    }

    /// <summary>
    /// Self-updater. Checks the GitHub releases API for the latest tagged release,
    /// downloads + extracts the release zip to the update staging folder, then
    /// hands off to a "selfupdate" instance so the running agent and watchdog can
    /// be stopped and the installed files replaced safely (Windows locks running
    /// exes, and this app's watchdog would otherwise restart a half-replaced build).
    /// </summary>
    public static class Updater
    {
        private const string UpdateFolderName = "update";

        private static readonly string BaseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC",
            UpdateFolderName);

        private static readonly string ErrorLogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LABSYNC", "error.log");

        // ------------------------------------------------------------------
        // Config
        // ------------------------------------------------------------------

        private static string GitHubApiBase => Get("GitHubApiBase", "https://api.github.com").TrimEnd('/');

        private static string GitHubOwner => Get("GitHubOwner", "DevOkss");

        private static string GitHubRepo => Get("GitHubRepo", "LABSYNC-REMOTE-DESKTOP");

        private static string GitHubToken => Get("GitHubToken", "");

        private static string Get(string key, string fallback)
        {
            try
            {
                return ConfigurationManager.AppSettings[key] ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private static void LogError(string message)
        {
            try
            {
                File.AppendAllText(ErrorLogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch
            {
                // Best effort.
            }
        }

        // ------------------------------------------------------------------
        // Check
        // ------------------------------------------------------------------

        /// <summary>
        /// Queries the latest GitHub release. Returns null when there is no
        /// release, no zip asset, or the local version is already current.
        /// Network/auth/parse errors are swallowed and logged (never fatal).
        /// </summary>
        public static async Task<UpdateInfo> CheckForUpdateAsync()
        {
            try
            {
                var url = $"{GitHubApiBase}/repos/{GitHubOwner}/{GitHubRepo}/releases/latest";
                string json;
                using (var client = CreateClient(timeoutSeconds: 15, acceptOctetStream: false))
                {
                    var resp = await client.GetAsync(url);
                    if (resp.StatusCode == HttpStatusCode.NotFound)
                    {
                        return null; // No releases published yet.
                    }
                    if (!resp.IsSuccessStatusCode)
                    {
                        LogError("GitHub release check failed: HTTP " + (int)resp.StatusCode);
                        return null;
                    }
                    json = await resp.Content.ReadAsStringAsync();
                }

                var release = JObject.Parse(json);
                var remote = ParseVersion((string)release["tag_name"]);
                if (remote == null)
                {
                    return null;
                }

                var local = ParseVersion(AgentConfig.AgentVersion);
                if (local != null && remote <= local)
                {
                    return null; // Already up to date.
                }

                var asset = (release["assets"] as JArray)?
                    .FirstOrDefault(a => ((string)a["name"])?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true);
                if (asset == null)
                {
                    return null;
                }

                return new UpdateInfo
                {
                    Version = remote.ToString(3),
                    AssetApiUrl = (string)asset["url"],
                    AssetName = (string)asset["name"],
                    ReleaseNotes = ((string)release["body"])?.Trim(),
                };
            }
            catch (Exception ex)
            {
                LogError("Update check failed: " + ex.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------
        // Download + stage
        // ------------------------------------------------------------------

        /// <summary>
        /// Downloads the release asset and extracts it to the staging folder.
        /// Returns the staging directory path, or null on failure.
        /// </summary>
        public static async Task<string> DownloadAndStageAsync(UpdateInfo info)
        {
            try
            {
                Directory.CreateDirectory(BaseDir);

                var staging = Path.Combine(BaseDir, "v" + info.Version);
                var zipPath = Path.Combine(BaseDir, info.AssetName ?? ("update-" + info.Version + ".zip"));

                TryDeleteDirectory(staging);
                TryDeleteFile(zipPath);

                using (var client = CreateClient(timeoutSeconds: 600, acceptOctetStream: true))
                using (var stream = await client.GetStreamAsync(info.AssetApiUrl))
                using (var file = File.Create(zipPath))
                {
                    await stream.CopyToAsync(file);
                }

                ZipFile.ExtractToDirectory(zipPath, staging);
                if (!File.Exists(Path.Combine(staging, "labsync-desktop.exe")))
                {
                    LogError("Update package is missing labsync-desktop.exe: " + staging);
                    return null;
                }

                return staging;
            }
            catch (Exception ex)
            {
                LogError("Update download failed: " + ex.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------
        // Self-update (runs from the staging copy of the new exe)
        // ------------------------------------------------------------------

        /// <summary>
        /// Applies a staged update: stops the watchdog + agent, replaces the
        /// installed files, then relaunches the agent. Runs as the new exe from
        /// the staging folder so the installed exe is not locked.
        /// </summary>
        public static void SelfUpdate(string staging, string install, string relaunchArguments)
        {
            try
            {
                Watchdog.SetStopFlag();

                KillAllAgentProcesses();

                if (Directory.Exists(staging))
                {
                    foreach (var file in Directory.GetFiles(staging))
                    {
                        var dest = Path.Combine(install, Path.GetFileName(file));
                        try
                        {
                            File.Copy(file, dest, true);
                        }
                        catch (Exception ex)
                        {
                            LogError("Failed to copy " + Path.GetFileName(file) + ": " + ex.Message);
                        }
                    }
                }

                Watchdog.ClearStopFlag();
            }
            catch (Exception ex)
            {
                LogError("Self-update failed: " + ex.Message);
                Watchdog.ClearStopFlag();
            }

            try
            {
                // Relaunch the installed agent (best-effort; watchdog/task bring it
                // back shortly if this fails).
                var exe = Path.Combine(install, "labsync-desktop.exe");
                if (string.IsNullOrWhiteSpace(relaunchArguments))
                {
                    relaunchArguments = "--autostart";
                }
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = relaunchArguments,
                    UseShellExecute = true,
                });
            }
            catch (Exception ex)
            {
                LogError("Failed to relaunch agent after update: " + ex.Message);
            }
        }

        /// <summary>
        /// Kills every labsync-desktop process except the current one (this is the
        /// staging updater), so the installed exe is not locked. Waits for exit and
        /// re-kills anything a watchdog started in the meantime.
        /// </summary>
        private static void KillAllAgentProcesses()
        {
            try
            {
                var self = Process.GetCurrentProcess().Id;
                var deadline = DateTime.UtcNow.AddSeconds(15);

                while (DateTime.UtcNow < deadline)
                {
                    var others = Process.GetProcessesByName("labsync-desktop")
                        .Where(p => p.Id != self)
                        .ToArray();

                    if (others.Length == 0)
                    {
                        return;
                    }

                    foreach (var p in others)
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch
                        {
                            // Process may have exited already.
                        }
                    }

                    Thread.Sleep(1000);
                }
            }
            catch (Exception ex)
            {
                LogError("Failed to stop running agent processes: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static HttpClient CreateClient(int timeoutSeconds, bool acceptOctetStream)
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            client.DefaultRequestHeaders.Add("User-Agent", "labsync-desktop");
            client.DefaultRequestHeaders.Add("Accept", acceptOctetStream ? "application/octet-stream" : "application/vnd.github+json");
            if (!string.IsNullOrEmpty(GitHubToken))
            {
                client.DefaultRequestHeaders.Add("Authorization", "Bearer " + GitHubToken);
            }
            return client;
        }

        /// <summary>Parses a version string like "v1.0.1" or "1.0" into a Version.</summary>
        private static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var s = text.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
            }

            var parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4 || parts.Any(p => !int.TryParse(p, out _)))
            {
                return null;
            }

            if (parts.Length == 2)
            {
                s += ".0";
            }

            return Version.TryParse(s, out var version) ? version : null;
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best effort.
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
                // Best effort.
            }
        }
    }
}