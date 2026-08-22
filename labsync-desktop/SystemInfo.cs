using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using Microsoft.VisualBasic.Devices;
using Microsoft.Win32;

namespace labsync_desktop
{
    /// <summary>
    /// Gathers the machine specs shown in the registration preview and sent to
    /// the server (as the optional "specs" object) when the PC is registered.
    /// </summary>
    public static class SystemInfo
    {
        public static string CpuName()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    var name = key?.GetValue("ProcessorNameString")?.ToString();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        return name.Trim();
                    }
                }
            }
            catch
            {
                // Fall through to the generic value.
            }
            return Environment.Is64BitOperatingSystem ? "x64 processor" : "x86 processor";
        }

        public static string TotalMemoryGb()
        {
            try
            {
                var info = new ComputerInfo();
                var gb = info.TotalPhysicalMemory / 1024.0 / 1024.0 / 1024.0;
                return Math.Round(gb, 1) + " GB";
            }
            catch
            {
                return "unknown";
            }
        }

        /// <summary>
        /// Friendly OS name from the registry (Environment.OSVersion reports the
        /// kernel version, e.g. NT 6.2, for Win10/11 on .NET Framework).
        /// </summary>
        public static string OsVersion()
        {
            var arch = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    var product = key?.GetValue("ProductName")?.ToString();
                    var build = key?.GetValue("CurrentBuild")?.ToString();
                    var display = key?.GetValue("DisplayVersion")?.ToString();
                    if (!string.IsNullOrWhiteSpace(product))
                    {
                        // Windows 11 reports build >= 22000 but some installs leave
                        // ProductName as "Windows 10 ..." in the registry.
                        int buildNumber = 0;
                        int.TryParse(build, out buildNumber);
                        if (buildNumber >= 22000 && product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                        {
                            product = "Windows 11" + product.Substring("Windows 10".Length);
                        }

                        var version = string.IsNullOrWhiteSpace(display)
                            ? "build " + build
                            : display + " (build " + build + ")";
                        return product + " " + version + " (" + arch + ")";
                    }
                }
            }
            catch
            {
                // Fall through.
            }
            return Environment.OSVersion.VersionString + " (" + arch + ")";
        }

        /// <summary>
        /// GPU names from the display-class registry key (e.g. NVIDIA + Intel iGPU).
        /// </summary>
        public static string GpuName()
        {
            var gpus = new List<string>();
            try
            {
                using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (root != null)
                    {
                        foreach (var sub in root.GetSubKeyNames())
                        {
                            using (var subKey = root.OpenSubKey(sub))
                            {
                                var desc = subKey?.GetValue("DriverDesc")?.ToString();
                                if (!string.IsNullOrWhiteSpace(desc) && !desc.Contains("Basic Display"))
                                {
                                    if (!gpus.Contains(desc))
                                    {
                                        gpus.Add(desc);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fall through.
            }
            return gpus.Count > 0 ? string.Join("; ", gpus) : "unknown";
        }

        /// <summary>
        /// Physical disk storage with media type, e.g. "1.0 TB SSD; 1.0 TB HDD".
        /// Falls back to total fixed-drive capacity when WMI is unavailable.
        /// </summary>
        public static string StorageSummary()
        {
            var parts = new List<string>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT Size, MediaType, BusType, FriendlyName FROM MSFT_PhysicalDisk"))
                {
                    foreach (var o in searcher.Get())
                    {
                        var size = o["Size"] != null ? Convert.ToUInt64(o["Size"]) : 0UL;
                        if (size == 0)
                        {
                            continue;
                        }
                        var media = o["MediaType"] != null ? Convert.ToInt32(o["MediaType"]) : 0;
                        var bus = o["BusType"] != null ? Convert.ToInt32(o["BusType"]) : 0;
                        var friendly = o["FriendlyName"]?.ToString();
                        parts.Add(FormatSize(size) + " " + MediaLabel(media, bus, friendly));
                    }
                }
            }
            catch
            {
                // Fall through to the drive-based fallback.
            }

            if (parts.Count > 0)
            {
                return string.Join("; ", parts);
            }

            try
            {
                long total = 0;
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                    {
                        total += drive.TotalSize;
                    }
                }
                if (total > 0)
                {
                    return FormatSize((ulong)total);
                }
            }
            catch
            {
                // Fall through.
            }

            return "unknown";
        }

        private static string MediaLabel(int mediaType, int busType, string friendlyName)
        {
            if (mediaType == 4 || mediaType == 2)
            {
                return "SSD";
            }
            if (mediaType == 3)
            {
                return "HDD";
            }
            if (mediaType == 5)
            {
                return "SCM";
            }
            // MediaType is often "Unspecified" (0); NVMe drives are always SSDs.
            if (busType == 17)
            {
                return "SSD";
            }
            var name = (friendlyName ?? string.Empty).ToLowerInvariant();
            if (name.Contains("ssd") || name.Contains("nvme"))
            {
                return "SSD";
            }
            return "Disk";
        }

        private static string FormatSize(ulong bytes)
        {
            var gb = bytes / 1024.0 / 1024.0 / 1024.0;
            if (gb >= 1000)
            {
                return Math.Round(gb / 1024.0, 1) + " TB";
            }
            return Math.Round(gb, 1) + " GB";
        }

        /// <summary>
        /// Composes the preview text ("what will be sent") shown in the registration dialog.
        /// </summary>
        public static string ComposePreview(string deviceIdentifier, string laboratoryCode, string unitNumber)
        {
            return string.Join(Environment.NewLine,
                "PC Name / Number : " + deviceIdentifier,
                "Hostname         : " + Environment.MachineName,
                "Laboratory       : " + laboratoryCode,
                "Unit Number      : " + unitNumber,
                "OS               : " + OsVersion(),
                "CPU              : " + CpuName(),
                "RAM              : " + TotalMemoryGb(),
                "Storage          : " + StorageSummary(),
                "GPU              : " + GpuName(),
                "Agent version    : " + AgentConfig.AgentVersion);
        }
    }
}
