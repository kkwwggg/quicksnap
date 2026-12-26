using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class AppConfig
    {
        public const int MaxRecentFolders = 5;

        public string SaveFolder { get; set; }
        public List<string> RecentFolders { get; set; }
        public bool UseDateSubfolder { get; set; }

        public uint FullScreenModifiers { get; set; }
        public Keys FullScreenKey { get; set; }

        public uint RegionModifiers { get; set; }
        public Keys RegionKey { get; set; }

        public uint RepeatRegionModifiers { get; set; }
        public Keys RepeatRegionKey { get; set; }

        public uint ActiveWindowModifiers { get; set; }
        public Keys ActiveWindowKey { get; set; }

        public uint UndoModifiers { get; set; }
        public Keys UndoKey { get; set; }

        public string ImageFormat { get; set; }
        public string FilePrefix { get; set; }
        public string NamingMode { get; set; }

        public bool CaptureAllMonitors { get; set; }
        public bool CopyToClipboard { get; set; }
        public bool ShowToast { get; set; }
        public bool EnableAnnotationMode { get; set; }
        public int DelaySeconds { get; set; }

        public bool PinAlwaysOnTop { get; set; }
        public bool AutoDockEdge { get; set; }
        public int ToolbarOpacityPercent { get; set; }
        public bool StartWithWindows { get; set; }

        public int ToolbarX { get; set; }
        public int ToolbarY { get; set; }

        public Rectangle LastRegion { get; set; }

        public AppConfig()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            SaveFolder = Path.Combine(desktop, "QuickSnap");
            RecentFolders = new List<string>();
            UseDateSubfolder = false;

            FullScreenModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            FullScreenKey = Keys.D1;

            RegionModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            RegionKey = Keys.D2;

            RepeatRegionModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            RepeatRegionKey = Keys.D3;

            ActiveWindowModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            ActiveWindowKey = Keys.D4;

            UndoModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            UndoKey = Keys.Back;

            ImageFormat = "png";
            FilePrefix = "shot";
            NamingMode = "timestamp";

            CaptureAllMonitors = false;
            CopyToClipboard = true;
            ShowToast = true;
            EnableAnnotationMode = false;
            DelaySeconds = 3;

            PinAlwaysOnTop = true;
            AutoDockEdge = false;
            ToolbarOpacityPercent = 96;
            StartWithWindows = false;

            ToolbarX = -1;
            ToolbarY = -1;
            LastRegion = Rectangle.Empty;
        }

        public AppConfig Clone()
        {
            AppConfig copy = new AppConfig();
            copy.SaveFolder = SaveFolder;
            copy.RecentFolders = new List<string>(RecentFolders);
            copy.UseDateSubfolder = UseDateSubfolder;
            copy.FullScreenModifiers = FullScreenModifiers;
            copy.FullScreenKey = FullScreenKey;
            copy.RegionModifiers = RegionModifiers;
            copy.RegionKey = RegionKey;
            copy.RepeatRegionModifiers = RepeatRegionModifiers;
            copy.RepeatRegionKey = RepeatRegionKey;
            copy.ActiveWindowModifiers = ActiveWindowModifiers;
            copy.ActiveWindowKey = ActiveWindowKey;
            copy.UndoModifiers = UndoModifiers;
            copy.UndoKey = UndoKey;
            copy.ImageFormat = ImageFormat;
            copy.FilePrefix = FilePrefix;
            copy.NamingMode = NamingMode;
            copy.CaptureAllMonitors = CaptureAllMonitors;
            copy.CopyToClipboard = CopyToClipboard;
            copy.ShowToast = ShowToast;
            copy.EnableAnnotationMode = EnableAnnotationMode;
            copy.DelaySeconds = DelaySeconds;
            copy.PinAlwaysOnTop = PinAlwaysOnTop;
            copy.AutoDockEdge = AutoDockEdge;
            copy.ToolbarOpacityPercent = ToolbarOpacityPercent;
            copy.StartWithWindows = StartWithWindows;
            copy.ToolbarX = ToolbarX;
            copy.ToolbarY = ToolbarY;
            copy.LastRegion = LastRegion;
            return copy;
        }

        public void SetSaveFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            string normalized = folder.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (normalized.Length == 2 && normalized[1] == ':')
            {
                normalized += Path.DirectorySeparatorChar;
            }

            SaveFolder = normalized;
            AddRecentFolder(normalized);
        }

        public void AddRecentFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            for (int i = RecentFolders.Count - 1; i >= 0; i--)
            {
                if (string.Equals(RecentFolders[i], folder, StringComparison.OrdinalIgnoreCase))
                {
                    RecentFolders.RemoveAt(i);
                }
            }

            RecentFolders.Insert(0, folder);
            while (RecentFolders.Count > MaxRecentFolders)
            {
                RecentFolders.RemoveAt(RecentFolders.Count - 1);
            }
        }

        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string portablePath = Path.Combine(exeDir, "quicksnap.ini");
            if (File.Exists(portablePath))
            {
                return portablePath;
            }

            try
            {
                string probe = Path.Combine(exeDir, ".quicksnap_write_test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return portablePath;
            }
            catch
            {
                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "QuickSnap");
                if (!Directory.Exists(appData))
                {
                    Directory.CreateDirectory(appData);
                }
                return Path.Combine(appData, "quicksnap.ini");
            }
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            string path = GetConfigPath();
            if (File.Exists(path))
            {
                try
                {
                    int rx = 0, ry = 0, rw = 0, rh = 0;
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        {
                            continue;
                        }

                        int sep = line.IndexOf('=');
                        if (sep <= 0)
                        {
                            continue;
                        }

                        string key = line.Substring(0, sep).Trim();
                        string val = line.Substring(sep + 1).Trim();
                        ApplyValue(cfg, key, val, ref rx, ref ry, ref rw, ref rh);
                    }

                    if (rw >= 4 && rh >= 4)
                    {
                        cfg.LastRegion = new Rectangle(rx, ry, rw, rh);
                    }
                }
                catch
                {
                }
            }

            cfg.AddRecentFolder(cfg.SaveFolder);
            cfg.StartWithWindows = StartupHelper.IsAutoStartEnabled();
            return cfg;
        }

        private static void ApplyValue(AppConfig cfg, string key, string val, ref int rx, ref int ry, ref int rw, ref int rh)
        {
            uint uVal;
            int iVal;
            bool bVal;

            if (key == "SaveFolder" && val.Length > 0)
            {
                cfg.SaveFolder = val;
            }
            else if (key == "RecentFolders" && val.Length > 0)
            {
                string[] parts = val.Split('|');
                cfg.RecentFolders.Clear();
                for (int i = 0; i < parts.Length; i++)
                {
                    string item = parts[i].Trim();
                    if (item.Length > 0 && cfg.RecentFolders.Count < MaxRecentFolders)
                    {
                        cfg.RecentFolders.Add(item);
                    }
                }
            }
            else if (key == "UseDateSubfolder" && bool.TryParse(val, out bVal))
            {
                cfg.UseDateSubfolder = bVal;
            }
            else if (key == "FullScreenModifiers" && uint.TryParse(val, out uVal))
            {
                cfg.FullScreenModifiers = uVal;
            }
            else if (key == "FullScreenKey" && int.TryParse(val, out iVal))
            {
                cfg.FullScreenKey = (Keys)iVal;
            }
            else if (key == "RegionModifiers" && uint.TryParse(val, out uVal))
            {
                cfg.RegionModifiers = uVal;
            }
            else if (key == "RegionKey" && int.TryParse(val, out iVal))
            {
                cfg.RegionKey = (Keys)iVal;
            }
            else if (key == "RepeatRegionModifiers" && uint.TryParse(val, out uVal))
            {
                cfg.RepeatRegionModifiers = uVal;
            }
            else if (key == "RepeatRegionKey" && int.TryParse(val, out iVal))
            {
                cfg.RepeatRegionKey = (Keys)iVal;
            }
            else if (key == "ActiveWindowModifiers" && uint.TryParse(val, out uVal))
            {
                cfg.ActiveWindowModifiers = uVal;
            }
            else if (key == "ActiveWindowKey" && int.TryParse(val, out iVal))
            {
                cfg.ActiveWindowKey = (Keys)iVal;
            }
            else if (key == "UndoModifiers" && uint.TryParse(val, out uVal))
            {
                cfg.UndoModifiers = uVal;
            }
            else if (key == "UndoKey" && int.TryParse(val, out iVal))
            {
                cfg.UndoKey = (Keys)iVal;
            }
            else if (key == "ImageFormat" && (val == "png" || val == "jpg"))
            {
                cfg.ImageFormat = val;
            }
            else if (key == "FilePrefix" && val.Length > 0)
            {
                cfg.FilePrefix = SanitizePrefix(val);
            }
            else if (key == "NamingMode" && (val == "timestamp" || val == "sequence"))
            {
                cfg.NamingMode = val;
            }
            else if (key == "CaptureAllMonitors" && bool.TryParse(val, out bVal))
            {
                cfg.CaptureAllMonitors = bVal;
            }
            else if (key == "CopyToClipboard" && bool.TryParse(val, out bVal))
            {
                cfg.CopyToClipboard = bVal;
            }
            else if (key == "ShowToast" && bool.TryParse(val, out bVal))
            {
                cfg.ShowToast = bVal;
            }
            else if (key == "EnableAnnotationMode" && bool.TryParse(val, out bVal))
            {
                cfg.EnableAnnotationMode = bVal;
            }
            else if (key == "DelaySeconds" && int.TryParse(val, out iVal))
            {
                cfg.DelaySeconds = (iVal == 5) ? 5 : 3;
            }
            else if (key == "PinAlwaysOnTop" && bool.TryParse(val, out bVal))
            {
                cfg.PinAlwaysOnTop = bVal;
            }
            else if (key == "AutoDockEdge" && bool.TryParse(val, out bVal))
            {
                cfg.AutoDockEdge = bVal;
            }
            else if (key == "ToolbarOpacityPercent" && int.TryParse(val, out iVal))
            {
                cfg.ToolbarOpacityPercent = Math.Max(60, Math.Min(100, iVal));
            }
            else if (key == "ToolbarX" && int.TryParse(val, out iVal))
            {
                cfg.ToolbarX = iVal;
            }
            else if (key == "ToolbarY" && int.TryParse(val, out iVal))
            {
                cfg.ToolbarY = iVal;
            }
            else if (key == "LastRegionX" && int.TryParse(val, out iVal))
            {
                rx = iVal;
            }
            else if (key == "LastRegionY" && int.TryParse(val, out iVal))
            {
                ry = iVal;
            }
            else if (key == "LastRegionW" && int.TryParse(val, out iVal))
            {
                rw = iVal;
            }
            else if (key == "LastRegionH" && int.TryParse(val, out iVal))
            {
                rh = iVal;
            }
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# QuickSnap Configuration");
                sb.AppendLine("SaveFolder=" + SaveFolder);
                sb.AppendLine("RecentFolders=" + string.Join("|", RecentFolders.ToArray()));
                sb.AppendLine("UseDateSubfolder=" + UseDateSubfolder.ToString());
                sb.AppendLine("FullScreenModifiers=" + FullScreenModifiers.ToString());
                sb.AppendLine("FullScreenKey=" + ((int)FullScreenKey).ToString());
                sb.AppendLine("RegionModifiers=" + RegionModifiers.ToString());
                sb.AppendLine("RegionKey=" + ((int)RegionKey).ToString());
                sb.AppendLine("RepeatRegionModifiers=" + RepeatRegionModifiers.ToString());
                sb.AppendLine("RepeatRegionKey=" + ((int)RepeatRegionKey).ToString());
                sb.AppendLine("ActiveWindowModifiers=" + ActiveWindowModifiers.ToString());
                sb.AppendLine("ActiveWindowKey=" + ((int)ActiveWindowKey).ToString());
                sb.AppendLine("UndoModifiers=" + UndoModifiers.ToString());
                sb.AppendLine("UndoKey=" + ((int)UndoKey).ToString());
                sb.AppendLine("ImageFormat=" + ImageFormat);
                sb.AppendLine("FilePrefix=" + SanitizePrefix(FilePrefix));
                sb.AppendLine("NamingMode=" + NamingMode);
                sb.AppendLine("CaptureAllMonitors=" + CaptureAllMonitors.ToString());
                sb.AppendLine("CopyToClipboard=" + CopyToClipboard.ToString());
                sb.AppendLine("ShowToast=" + ShowToast.ToString());
                sb.AppendLine("EnableAnnotationMode=" + EnableAnnotationMode.ToString());
                sb.AppendLine("DelaySeconds=" + DelaySeconds.ToString());
                sb.AppendLine("PinAlwaysOnTop=" + PinAlwaysOnTop.ToString());
                sb.AppendLine("AutoDockEdge=" + AutoDockEdge.ToString());
                sb.AppendLine("ToolbarOpacityPercent=" + ToolbarOpacityPercent.ToString());
                sb.AppendLine("ToolbarX=" + ToolbarX.ToString());
                sb.AppendLine("ToolbarY=" + ToolbarY.ToString());
                sb.AppendLine("LastRegionX=" + LastRegion.X.ToString());
                sb.AppendLine("LastRegionY=" + LastRegion.Y.ToString());
                sb.AppendLine("LastRegionW=" + LastRegion.Width.ToString());
                sb.AppendLine("LastRegionH=" + LastRegion.Height.ToString());
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public static string SanitizePrefix(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "shot";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (Array.IndexOf(invalid, ch) < 0)
                {
                    sb.Append(ch);
                }
            }

            string cleaned = sb.ToString().Trim();
            return cleaned.Length == 0 ? "shot" : cleaned;
        }

        public static string FormatHotkey(uint modifiers, Keys key)
        {
            List<string> parts = new List<string>();
            if ((modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            parts.Add(FormatKeyName(key));
            return string.Join("+", parts.ToArray());
        }

        public static string FormatKeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                return ((int)(key - Keys.D0)).ToString();
            }
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            {
                return "Num" + ((int)(key - Keys.NumPad0)).ToString();
            }
            if (key == Keys.Back)
            {
                return "Backspace";
            }
            return key.ToString();
        }
    }
}
