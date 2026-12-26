using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class AppConfig
    {
        public string SaveFolder { get; set; }
        public uint FullScreenModifiers { get; set; }
        public Keys FullScreenKey { get; set; }
        public uint RegionModifiers { get; set; }
        public Keys RegionKey { get; set; }
        public string ImageFormat { get; set; }
        public string FilePrefix { get; set; }
        public string NamingMode { get; set; }
        public bool CaptureAllMonitors { get; set; }
        public bool CopyToClipboard { get; set; }
        public bool ShowToast { get; set; }
        public int ToolbarX { get; set; }
        public int ToolbarY { get; set; }

        public AppConfig()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            SaveFolder = Path.Combine(desktop, "QuickSnap");
            FullScreenModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            FullScreenKey = Keys.D1;
            RegionModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            RegionKey = Keys.D2;
            ImageFormat = "png";
            FilePrefix = "shot";
            NamingMode = "timestamp";
            CaptureAllMonitors = false;
            CopyToClipboard = true;
            ShowToast = true;
            ToolbarX = -1;
            ToolbarY = -1;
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
            if (!File.Exists(path))
            {
                return cfg;
            }

            try
            {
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
                    ApplyValue(cfg, key, val);
                }
            }
            catch
            {
            }

            return cfg;
        }

        private static void ApplyValue(AppConfig cfg, string key, string val)
        {
            uint uVal;
            int iVal;
            bool bVal;

            if (key == "SaveFolder" && val.Length > 0)
            {
                cfg.SaveFolder = val;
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
            else if (key == "ToolbarX" && int.TryParse(val, out iVal))
            {
                cfg.ToolbarX = iVal;
            }
            else if (key == "ToolbarY" && int.TryParse(val, out iVal))
            {
                cfg.ToolbarY = iVal;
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
                sb.AppendLine("FullScreenModifiers=" + FullScreenModifiers.ToString());
                sb.AppendLine("FullScreenKey=" + ((int)FullScreenKey).ToString());
                sb.AppendLine("RegionModifiers=" + RegionModifiers.ToString());
                sb.AppendLine("RegionKey=" + ((int)RegionKey).ToString());
                sb.AppendLine("ImageFormat=" + ImageFormat);
                sb.AppendLine("FilePrefix=" + SanitizePrefix(FilePrefix));
                sb.AppendLine("NamingMode=" + NamingMode);
                sb.AppendLine("CaptureAllMonitors=" + CaptureAllMonitors.ToString());
                sb.AppendLine("CopyToClipboard=" + CopyToClipboard.ToString());
                sb.AppendLine("ShowToast=" + ShowToast.ToString());
                sb.AppendLine("ToolbarX=" + ToolbarX.ToString());
                sb.AppendLine("ToolbarY=" + ToolbarY.ToString());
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
            return key.ToString();
        }
    }
}
