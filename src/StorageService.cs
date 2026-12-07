using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace DailyPulseWidget
{
    public static class StorageService
    {
        private const string AppFolderName = "DailyPulseWidget";
        private const string StartupValueName = "DailyPulseWidget";

        public static string GetDataDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, AppFolderName);
        }

        public static string GetDataFilePath()
        {
            return Path.Combine(GetDataDirectory(), "data.json");
        }

        public static WidgetState Load()
        {
            string filePath = GetDataFilePath();
            string backupPath = filePath + ".bak";

            WidgetState state = TryDeserialize(filePath);
            if (state == null && File.Exists(backupPath))
            {
                state = TryDeserialize(backupPath);
            }

            if (state == null)
            {
                state = new WidgetState();
            }

            if (state.Tasks == null) state.Tasks = new System.Collections.Generic.List<TaskItem>();
            if (state.History == null) state.History = new System.Collections.Generic.List<DayActivity>();
            if (state.Settings == null) state.Settings = new WidgetSettings();

            return state;
        }

        private static WidgetState TryDeserialize(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0) return null;

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(WidgetState));
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    return serializer.ReadObject(ms) as WidgetState;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void Save(WidgetState state)
        {
            try
            {
                string dir = GetDataDirectory();
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string filePath = GetDataFilePath();
                string tempPath = filePath + ".tmp";
                string backupPath = filePath + ".bak";

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(WidgetState));
                byte[] bytes;
                using (MemoryStream ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, state);
                    bytes = ms.ToArray();
                }

                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(filePath))
                {
                    File.Copy(filePath, backupPath, true);
                    File.Delete(filePath);
                }
                File.Move(tempPath, filePath);
            }
            catch
            {
                // Keep app responsive even if disk is temporarily locked
            }
        }

        public static void SetStartupEnabled(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        key.SetValue(StartupValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                }
            }
            catch
            {
                // Ignore registry access issues
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return false;
                    return key.GetValue(StartupValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
