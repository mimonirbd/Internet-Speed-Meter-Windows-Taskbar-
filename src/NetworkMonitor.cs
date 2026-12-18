using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;

namespace InternetSpeedMeter
{
    public class AdapterInfo
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public bool IsOperational { get; set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public struct SpeedSample
    {
        public double DownloadBytesPerSec;
        public double UploadBytesPerSec;
        public long SessionDownloadBytes;
        public long SessionUploadBytes;
        public string ActiveAdapterSummary;
    }

    public class NetworkMonitor
    {
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private long _lastRxBytes;
        private long _lastTxBytes;
        private long _sessionRxBytes;
        private long _sessionTxBytes;
        private bool _initialized;
        private string _lastAdapterId = "";

        public List<AdapterInfo> GetAvailableAdapters()
        {
            List<AdapterInfo> list = new List<AdapterInfo>();
            list.Add(new AdapterInfo
            {
                Id = "",
                DisplayName = "Auto (Active Physical Adapters)",
                IsOperational = true
            });

            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface nic in nics)
                {
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    string status = nic.OperationalStatus == OperationalStatus.Up ? "Up" : nic.OperationalStatus.ToString();
                    list.Add(new AdapterInfo
                    {
                        Id = nic.Id,
                        DisplayName = nic.Name + " (" + nic.Description + ") [" + status + "]",
                        IsOperational = nic.OperationalStatus == OperationalStatus.Up
                    });
                }
            }
            catch
            {
                // Ignore enumeration error
            }

            return list;
        }

        public void ResetSession()
        {
            _sessionRxBytes = 0;
            _sessionTxBytes = 0;
            _initialized = false;
        }

        public SpeedSample Sample(string adapterId)
        {
            string targetId = adapterId ?? "";
            if (!string.Equals(_lastAdapterId, targetId, StringComparison.OrdinalIgnoreCase))
            {
                _lastAdapterId = targetId;
                _initialized = false;
            }

            long rx = 0;
            long tx = 0;
            string summary = "Disconnected";

            ReadTotals(targetId, out rx, out tx, out summary);

            if (!_initialized)
            {
                _lastRxBytes = rx;
                _lastTxBytes = tx;
                _stopwatch.Restart();
                _initialized = true;
                return new SpeedSample
                {
                    DownloadBytesPerSec = 0,
                    UploadBytesPerSec = 0,
                    SessionDownloadBytes = _sessionRxBytes,
                    SessionUploadBytes = _sessionTxBytes,
                    ActiveAdapterSummary = summary
                };
            }

            double elapsed = _stopwatch.Elapsed.TotalSeconds;
            _stopwatch.Restart();

            if (elapsed <= 0.05 || elapsed > 10.0)
            {
                _lastRxBytes = rx;
                _lastTxBytes = tx;
                return new SpeedSample
                {
                    DownloadBytesPerSec = 0,
                    UploadBytesPerSec = 0,
                    SessionDownloadBytes = _sessionRxBytes,
                    SessionUploadBytes = _sessionTxBytes,
                    ActiveAdapterSummary = summary
                };
            }

            long deltaRx = rx - _lastRxBytes;
            long deltaTx = tx - _lastTxBytes;
            _lastRxBytes = rx;
            _lastTxBytes = tx;

            if (deltaRx < 0) deltaRx = 0;
            if (deltaTx < 0) deltaTx = 0;

            _sessionRxBytes += deltaRx;
            _sessionTxBytes += deltaTx;

            return new SpeedSample
            {
                DownloadBytesPerSec = deltaRx / elapsed,
                UploadBytesPerSec = deltaTx / elapsed,
                SessionDownloadBytes = _sessionRxBytes,
                SessionUploadBytes = _sessionTxBytes,
                ActiveAdapterSummary = summary
            };
        }

        private static void ReadTotals(string adapterId, out long totalRx, out long totalTx, out string summary)
        {
            totalRx = 0;
            totalTx = 0;
            summary = "No active network";

            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();

                if (!string.IsNullOrEmpty(adapterId))
                {
                    foreach (NetworkInterface nic in nics)
                    {
                        if (string.Equals(nic.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                        {
                            if (nic.OperationalStatus == OperationalStatus.Up)
                            {
                                IPInterfaceStatistics stats = nic.GetIPStatistics();
                                totalRx = stats.BytesReceived;
                                totalTx = stats.BytesSent;
                                summary = nic.Name;
                            }
                            else
                            {
                                summary = nic.Name + " (Down)";
                            }
                            return;
                        }
                    }
                    summary = "Adapter not found";
                    return;
                }

                // Auto mode: prefer physical operational adapters first to avoid double-counting virtual switches/VPNs
                List<string> activeNames = new List<string>();
                long fallbackRx = 0;
                long fallbackTx = 0;
                List<string> fallbackNames = new List<string>();

                foreach (NetworkInterface nic in nics)
                {
                    if (nic.OperationalStatus != OperationalStatus.Up)
                        continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    IPInterfaceStatistics stats;
                    try
                    {
                        stats = nic.GetIPStatistics();
                    }
                    catch
                    {
                        continue;
                    }

                    if (IsLikelyVirtualOrFilter(nic))
                    {
                        fallbackRx += stats.BytesReceived;
                        fallbackTx += stats.BytesSent;
                        fallbackNames.Add(nic.Name);
                    }
                    else
                    {
                        totalRx += stats.BytesReceived;
                        totalTx += stats.BytesSent;
                        activeNames.Add(nic.Name);
                    }
                }

                if (activeNames.Count > 0)
                {
                    summary = string.Join(", ", activeNames.ToArray());
                }
                else if (fallbackNames.Count > 0)
                {
                    totalRx = fallbackRx;
                    totalTx = fallbackTx;
                    summary = string.Join(", ", fallbackNames.ToArray());
                }
            }
            catch
            {
                // Keep zero totals on transient network stack error
            }
        }

        private static bool IsLikelyVirtualOrFilter(NetworkInterface nic)
        {
            string desc = (nic.Description ?? "").ToLowerInvariant();
            string name = (nic.Name ?? "").ToLowerInvariant();

            string[] virtualMarkers =
            {
                "virtual", "hyper-v", "vethernet", "vmware", "virtualbox",
                "bluetooth", "wi-fi direct", "tap-", "wintun", "npcap",
                "loopback", "teredo", "6to4", "ip-https", "wsl"
            };

            foreach (string marker in virtualMarkers)
            {
                if (desc.Contains(marker) || name.Contains(marker))
                    return true;
            }
            return false;
        }

        public static string FormatSpeed(double bytesPerSec, SpeedUnitMode mode, UnitCaseStyle caseStyle, int decimals)
        {
            if (bytesPerSec < 0) bytesPerSec = 0;

            string fmt = decimals == 0 ? "0" : (decimals == 1 ? "0.0" : "0.00");
            double value;
            string unit;

            if (mode == SpeedUnitMode.FixedMBpsBytes)
            {
                value = bytesPerSec / (1024.0 * 1024.0);
                unit = ApplyUnitCase("MB/s", "MBPS", "mb/s", caseStyle);
            }
            else if (mode == SpeedUnitMode.FixedMbpsBits)
            {
                value = (bytesPerSec * 8.0) / 1000000.0;
                unit = ApplyUnitCase("Mbps", "MBPS", "mbps", caseStyle);
            }
            else if (mode == SpeedUnitMode.AutoBits)
            {
                double bitsPerSec = bytesPerSec * 8.0;
                if (bitsPerSec < 1000.0)
                {
                    value = bitsPerSec;
                    unit = ApplyUnitCase("bps", "BPS", "bps", caseStyle);
                }
                else if (bitsPerSec < 1000000.0)
                {
                    value = bitsPerSec / 1000.0;
                    unit = ApplyUnitCase("Kbps", "KBPS", "kbps", caseStyle);
                }
                else if (bitsPerSec < 1000000000.0)
                {
                    value = bitsPerSec / 1000000.0;
                    unit = ApplyUnitCase("Mbps", "MBPS", "mbps", caseStyle);
                }
                else
                {
                    value = bitsPerSec / 1000000000.0;
                    unit = ApplyUnitCase("Gbps", "GBPS", "gbps", caseStyle);
                }
            }
            else // AutoBytes
            {
                if (bytesPerSec < 1024.0)
                {
                    value = bytesPerSec;
                    unit = ApplyUnitCase("B/s", "BPS", "b/s", caseStyle);
                }
                else if (bytesPerSec < 1024.0 * 1024.0)
                {
                    value = bytesPerSec / 1024.0;
                    unit = ApplyUnitCase("KB/s", "KBPS", "kb/s", caseStyle);
                }
                else if (bytesPerSec < 1024.0 * 1024.0 * 1024.0)
                {
                    value = bytesPerSec / (1024.0 * 1024.0);
                    unit = ApplyUnitCase("MB/s", "MBPS", "mb/s", caseStyle);
                }
                else
                {
                    value = bytesPerSec / (1024.0 * 1024.0 * 1024.0);
                    unit = ApplyUnitCase("GB/s", "GBPS", "gb/s", caseStyle);
                }
            }

            // Avoid "0.0" looking cluttered with tiny bps values when decimals > 0 for raw B/s or bps
            string numStr = (unit.Equals("B/s", StringComparison.OrdinalIgnoreCase) ||
                             unit.Equals("bps", StringComparison.OrdinalIgnoreCase))
                ? Math.Round(value).ToString("0", CultureInfo.InvariantCulture)
                : value.ToString(fmt, CultureInfo.InvariantCulture);

            return numStr + " " + unit;
        }

        private static string ApplyUnitCase(string standard, string upper, string lower, UnitCaseStyle style)
        {
            switch (style)
            {
                case UnitCaseStyle.Uppercase:
                    return upper;
                case UnitCaseStyle.Lowercase:
                    return lower;
                default:
                    return standard;
            }
        }

        public static string FormatBytesTotal(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024L * 1024)
                return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            if (bytes < 1024L * 1024 * 1024)
                return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " MB";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
        }
    }
}
