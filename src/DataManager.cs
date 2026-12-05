using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace BatteryMeter
{
    public static class DataManager
    {
        private static readonly string AppDataFolder;
        private static readonly string SettingsFile;
        private static readonly string HistoryFile;
        private static readonly JavaScriptSerializer Json;
        private static readonly object FileLock = new object();

        static DataManager()
        {
            AppDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatteryMeter");
            SettingsFile = Path.Combine(AppDataFolder, "settings.json");
            HistoryFile = Path.Combine(AppDataFolder, "history.json");
            Json = new JavaScriptSerializer();

            EnsureDataDirectory();
        }

        private static void EnsureDataDirectory()
        {
            try
            {
                if (!Directory.Exists(AppDataFolder))
                {
                    Directory.CreateDirectory(AppDataFolder);
                }
            }
            catch { }
        }

        private static void WriteAtomicUtf8(string path, string content)
        {
            EnsureDataDirectory();
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content, Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Copy(tempPath, path, true);
                try { File.Delete(tempPath); } catch { }
            }
            else
            {
                File.Move(tempPath, path);
            }
        }

        public static string GetDataDirectory()
        {
            return AppDataFolder;
        }

        public static AppSettings LoadSettings()
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(SettingsFile))
                    {
                        string text = File.ReadAllText(SettingsFile, Encoding.UTF8);
                        AppSettings s = Json.Deserialize<AppSettings>(text);
                        if (s != null)
                        {
                            s.Normalize();
                            return s;
                        }
                    }
                }
                catch { }
                return new AppSettings();
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (settings == null) return;
            lock (FileLock)
            {
                try
                {
                    settings.Normalize();
                    string text = Json.Serialize(settings);
                    WriteAtomicUtf8(SettingsFile, text);
                }
                catch { }
            }
        }

        public static List<BatteryRecord> LoadHistory()
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(HistoryFile))
                    {
                        string text = File.ReadAllText(HistoryFile, Encoding.UTF8);
                        List<BatteryRecord> list = Json.Deserialize<List<BatteryRecord>>(text);
                        if (list != null) return list;
                    }
                }
                catch { }
                return new List<BatteryRecord>();
            }
        }

        public static void SaveHistory(List<BatteryRecord> history)
        {
            if (history == null) return;
            lock (FileLock)
            {
                try
                {
                    string text = Json.Serialize(history);
                    WriteAtomicUtf8(HistoryFile, text);
                }
                catch { }
            }
        }

        public static void AppendOrUpdateHistory(BatteryRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.DateString)) return;

            lock (FileLock)
            {
                try
                {
                    List<BatteryRecord> history = LoadHistory();
                    int index = history.FindIndex(r => r.DateString == record.DateString);
                    if (index >= 0)
                    {
                        history[index] = record;
                    }
                    else
                    {
                        history.Add(record);
                    }
                    history.Sort((a, b) => string.Compare(a.DateString, b.DateString, StringComparison.Ordinal));
                    // Keep two years of daily snapshots; older data has no
                    // value for a wear trend and only grows the file.
                    while (history.Count > 730)
                    {
                        history.RemoveAt(0);
                    }
                    SaveHistory(history);
                }
                catch { }
            }
        }
    }
}
