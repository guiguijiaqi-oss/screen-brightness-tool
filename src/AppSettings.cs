using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace ScreenBrightness
{
    public class PresetItem
    {
        public string Name;
        public string Icon;
        public int Brightness;

        public PresetItem(string name, string icon, int brightness)
        {
            Name = name;
            Icon = icon;
            Brightness = brightness;
        }
    }

    public class AppSettings
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunName = "ScreenBrightnessTray";

        public int WheelStep = 5;
        public List<PresetItem> Presets = new List<PresetItem>();

        public static string SettingsFilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ScreenBrightnessTray");
                return Path.Combine(dir, "settings.ini");
            }
        }

        public AppSettings()
        {
            ResetDefaultPresets();
        }

        public void ResetDefaultPresets()
        {
            Presets.Clear();
            Presets.Add(new PresetItem("夜间", "🌙", 10));
            Presets.Add(new PresetItem("办公", "💻", 35));
            Presets.Add(new PresetItem("明亮", "☀", 70));
            Presets.Add(new PresetItem("极亮", "✦", 100));
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path)) return s;

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (key == "WheelStep")
                    {
                        int step;
                        if (int.TryParse(val, out step) && step >= 1 && step <= 25)
                        {
                            s.WheelStep = step;
                        }
                    }
                    else if (key.StartsWith("Preset") && key.Length == 7)
                    {
                        int idx;
                        if (int.TryParse(key.Substring(6), out idx) && idx >= 0 && idx < s.Presets.Count)
                        {
                            int b;
                            if (int.TryParse(val, out b) && b >= 0 && b <= 100)
                            {
                                s.Presets[idx].Brightness = b;
                            }
                        }
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = SettingsFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                List<string> lines = new List<string>();
                lines.Add("# ScreenBrightnessTray 配置");
                lines.Add("WheelStep=" + WheelStep);
                for (int i = 0; i < Presets.Count; i++)
                {
                    lines.Add("Preset" + i + "=" + Presets[i].Brightness);
                }
                File.WriteAllLines(path, lines.ToArray());
            }
            catch { }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRunName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetAutoStart(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppRunName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppRunName) != null)
                        {
                            key.DeleteValue(AppRunName, false);
                        }
                    }
                }
            }
            catch { }
        }
    }
}
