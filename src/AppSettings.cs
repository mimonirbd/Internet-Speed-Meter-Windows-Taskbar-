using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace InternetSpeedMeter
{
    public enum SpeedUnitMode
    {
        AutoBytes = 0,       // B/s, KB/s, MB/s, GB/s
        AutoBits = 1,        // bps, Kbps, Mbps, Gbps
        FixedMBpsBytes = 2,  // Always MB/s
        FixedMbpsBits = 3    // Always Mbps
    }

    public enum UnitCaseStyle
    {
        Standard = 0,   // MB/s, Mbps
        Uppercase = 1,  // MBPS, KBPS
        Lowercase = 2   // mbps, kbps
    }

    public enum LayoutStyle
    {
        TwoLines = 0,
        SingleLine = 1
    }

    public enum PrefixStyle
    {
        Arrows = 0,       // ↓ / ↑
        Labels = 1,       // D: / U:
        DownloadOnly = 2,
        UploadOnly = 3
    }

    public enum PositionPreset
    {
        Custom = 0,
        TaskbarRight = 1,
        TaskbarLeft = 2,
        TopRight = 3,
        TopLeft = 4,
        BottomRight = 5,
        BottomLeft = 6
    }

    public class AppSettings
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryName = "InternetSpeedMeter";

        public string AdapterId { get; set; }
        public SpeedUnitMode UnitMode { get; set; }
        public UnitCaseStyle UnitCase { get; set; }
        public int DecimalPlaces { get; set; }
        public int UpdateIntervalMs { get; set; }

        public LayoutStyle Layout { get; set; }
        public PrefixStyle Prefix { get; set; }
        public bool UploadFirst { get; set; }
        public string FontName { get; set; }
        public float FontSize { get; set; }
        public bool FontBold { get; set; }

        public int DownloadColorArgb { get; set; }
        public int UploadColorArgb { get; set; }
        public int BackgroundColorArgb { get; set; }
        public int BackgroundOpacity { get; set; }
        public int CornerRadius { get; set; }
        public bool ShowBorder { get; set; }
        public int PaddingX { get; set; }
        public int PaddingY { get; set; }

        public PositionPreset PosPreset { get; set; }
        public bool RememberPosition { get; set; }
        public int LastX { get; set; }
        public int LastY { get; set; }
        public bool LockPosition { get; set; }
        public bool KeepAboveTaskbar { get; set; }
        public bool HideInFullscreen { get; set; }
        public bool ShowTrayIcon { get; set; }
        public bool RunAtStartup { get; set; }

        public AppSettings()
        {
            ResetToDefaults();
        }

        public void ResetToDefaults()
        {
            AdapterId = "";
            UnitMode = SpeedUnitMode.AutoBits;
            UnitCase = UnitCaseStyle.Standard;
            DecimalPlaces = 1;
            UpdateIntervalMs = 1000;

            Layout = LayoutStyle.TwoLines;
            Prefix = PrefixStyle.Arrows;
            UploadFirst = false;
            FontName = "Segoe UI";
            FontSize = 9.0f;
            FontBold = true;

            DownloadColorArgb = Color.FromArgb(255, 74, 222, 128).ToArgb();   // Crisp green
            UploadColorArgb = Color.FromArgb(255, 56, 189, 248).ToArgb();     // Crisp sky blue
            BackgroundColorArgb = Color.FromArgb(255, 24, 24, 27).ToArgb();   // Win11 dark neutral
            BackgroundOpacity = 215;
            CornerRadius = 6;
            ShowBorder = true;
            PaddingX = 8;
            PaddingY = 3;

            PosPreset = PositionPreset.TaskbarRight;
            RememberPosition = true;
            LastX = -1;
            LastY = -1;
            LockPosition = false;
            KeepAboveTaskbar = true;
            HideInFullscreen = true;
            ShowTrayIcon = true;
            RunAtStartup = true;
        }

        public AppSettings Clone()
        {
            return (AppSettings)MemberwiseClone();
        }

        public Color DownloadColor
        {
            get { return Color.FromArgb(DownloadColorArgb); }
            set { DownloadColorArgb = value.ToArgb(); }
        }

        public Color UploadColor
        {
            get { return Color.FromArgb(UploadColorArgb); }
            set { UploadColorArgb = value.ToArgb(); }
        }

        public Color BackgroundColor
        {
            get { return Color.FromArgb(BackgroundColorArgb); }
            set { BackgroundColorArgb = value.ToArgb(); }
        }

        public static string GetSettingsFilePath()
        {
            string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
            if (CanWriteToDirectory(AppDomain.CurrentDomain.BaseDirectory))
            {
                return localPath;
            }

            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "InternetSpeedMeter");
            Directory.CreateDirectory(appDataDir);
            return Path.Combine(appDataDir, "settings.ini");
        }

        private static bool CanWriteToDirectory(string dir)
        {
            try
            {
                string testFile = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                using (FileStream fs = File.Create(testFile, 1, FileOptions.DeleteOnClose))
                {
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            string path = GetSettingsFilePath();
            if (!File.Exists(path))
            {
                return settings;
            }

            try
            {
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string rawLine in File.ReadAllLines(path))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    map[key] = val;
                }

                settings.AdapterId = GetStr(map, "AdapterId", settings.AdapterId);
                settings.UnitMode = GetEnum(map, "UnitMode", settings.UnitMode);
                settings.UnitCase = GetEnum(map, "UnitCase", settings.UnitCase);
                settings.DecimalPlaces = Clamp(GetInt(map, "DecimalPlaces", settings.DecimalPlaces), 0, 2);
                settings.UpdateIntervalMs = Clamp(GetInt(map, "UpdateIntervalMs", settings.UpdateIntervalMs), 250, 10000);

                settings.Layout = GetEnum(map, "Layout", settings.Layout);
                settings.Prefix = GetEnum(map, "Prefix", settings.Prefix);
                settings.UploadFirst = GetBool(map, "UploadFirst", settings.UploadFirst);
                settings.FontName = GetStr(map, "FontName", settings.FontName);
                settings.FontSize = ClampFloat(GetFloat(map, "FontSize", settings.FontSize), 7.0f, 20.0f);
                settings.FontBold = GetBool(map, "FontBold", settings.FontBold);

                settings.DownloadColorArgb = GetInt(map, "DownloadColorArgb", settings.DownloadColorArgb);
                settings.UploadColorArgb = GetInt(map, "UploadColorArgb", settings.UploadColorArgb);
                settings.BackgroundColorArgb = GetInt(map, "BackgroundColorArgb", settings.BackgroundColorArgb);
                settings.BackgroundOpacity = Clamp(GetInt(map, "BackgroundOpacity", settings.BackgroundOpacity), 0, 255);
                settings.CornerRadius = Clamp(GetInt(map, "CornerRadius", settings.CornerRadius), 0, 16);
                settings.ShowBorder = GetBool(map, "ShowBorder", settings.ShowBorder);
                settings.PaddingX = Clamp(GetInt(map, "PaddingX", settings.PaddingX), 2, 24);
                settings.PaddingY = Clamp(GetInt(map, "PaddingY", settings.PaddingY), 1, 16);

                settings.PosPreset = GetEnum(map, "PosPreset", settings.PosPreset);
                settings.RememberPosition = GetBool(map, "RememberPosition", settings.RememberPosition);
                settings.LastX = GetInt(map, "LastX", settings.LastX);
                settings.LastY = GetInt(map, "LastY", settings.LastY);
                settings.LockPosition = GetBool(map, "LockPosition", settings.LockPosition);
                settings.KeepAboveTaskbar = GetBool(map, "KeepAboveTaskbar", settings.KeepAboveTaskbar);
                settings.HideInFullscreen = GetBool(map, "HideInFullscreen", settings.HideInFullscreen);
                settings.ShowTrayIcon = GetBool(map, "ShowTrayIcon", settings.ShowTrayIcon);
                settings.RunAtStartup = GetBool(map, "RunAtStartup", settings.RunAtStartup);
            }
            catch
            {
                // Keep valid defaults if settings file is corrupted
            }

            return settings;
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                List<string> lines = new List<string>
                {
                    "# Internet Speed Meter Settings",
                    "AdapterId=" + (AdapterId ?? ""),
                    "UnitMode=" + UnitMode,
                    "UnitCase=" + UnitCase,
                    "DecimalPlaces=" + DecimalPlaces.ToString(CultureInfo.InvariantCulture),
                    "UpdateIntervalMs=" + UpdateIntervalMs.ToString(CultureInfo.InvariantCulture),
                    "Layout=" + Layout,
                    "Prefix=" + Prefix,
                    "UploadFirst=" + UploadFirst,
                    "FontName=" + (FontName ?? "Segoe UI"),
                    "FontSize=" + FontSize.ToString(CultureInfo.InvariantCulture),
                    "FontBold=" + FontBold,
                    "DownloadColorArgb=" + DownloadColorArgb.ToString(CultureInfo.InvariantCulture),
                    "UploadColorArgb=" + UploadColorArgb.ToString(CultureInfo.InvariantCulture),
                    "BackgroundColorArgb=" + BackgroundColorArgb.ToString(CultureInfo.InvariantCulture),
                    "BackgroundOpacity=" + BackgroundOpacity.ToString(CultureInfo.InvariantCulture),
                    "CornerRadius=" + CornerRadius.ToString(CultureInfo.InvariantCulture),
                    "ShowBorder=" + ShowBorder,
                    "PaddingX=" + PaddingX.ToString(CultureInfo.InvariantCulture),
                    "PaddingY=" + PaddingY.ToString(CultureInfo.InvariantCulture),
                    "PosPreset=" + PosPreset,
                    "RememberPosition=" + RememberPosition,
                    "LastX=" + LastX.ToString(CultureInfo.InvariantCulture),
                    "LastY=" + LastY.ToString(CultureInfo.InvariantCulture),
                    "LockPosition=" + LockPosition,
                    "KeepAboveTaskbar=" + KeepAboveTaskbar,
                    "HideInFullscreen=" + HideInFullscreen,
                    "ShowTrayIcon=" + ShowTrayIcon,
                    "RunAtStartup=" + RunAtStartup
                };

                File.WriteAllLines(path, lines);
            }
            catch
            {
                // Ignore transient IO failures
            }
        }

        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRegistryName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public void SyncRunAtStartup(string executablePath)
        {
            SetRunAtStartup(RunAtStartup, executablePath);
        }

        public static void SetRunAtStartup(bool enable, string executablePath)
        {
            try
            {
                using (RegistryKey key = enable
                    ? Registry.CurrentUser.CreateSubKey(RunRegistryPath)
                    : Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string expected = "\"" + executablePath + "\"";
                        object current = key.GetValue(AppRegistryName);
                        if (current == null || !string.Equals(current.ToString(), expected, StringComparison.OrdinalIgnoreCase))
                        {
                            key.SetValue(AppRegistryName, expected);
                        }
                    }
                    else
                    {
                        key.DeleteValue(AppRegistryName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry access failure
            }
        }

        private static string GetStr(Dictionary<string, string> map, string key, string fallback)
        {
            string val;
            return map.TryGetValue(key, out val) ? val : fallback;
        }

        private static int GetInt(Dictionary<string, string> map, string key, int fallback)
        {
            string val;
            int parsed;
            return map.TryGetValue(key, out val) && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : fallback;
        }

        private static float GetFloat(Dictionary<string, string> map, string key, float fallback)
        {
            string val;
            float parsed;
            return map.TryGetValue(key, out val) && float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : fallback;
        }

        private static bool GetBool(Dictionary<string, string> map, string key, bool fallback)
        {
            string val;
            bool parsed;
            return map.TryGetValue(key, out val) && bool.TryParse(val, out parsed)
                ? parsed
                : fallback;
        }

        private static T GetEnum<T>(Dictionary<string, string> map, string key, T fallback) where T : struct
        {
            string val;
            T parsed;
            return map.TryGetValue(key, out val) && Enum.TryParse(val, true, out parsed)
                ? parsed
                : fallback;
        }

        private static int Clamp(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
