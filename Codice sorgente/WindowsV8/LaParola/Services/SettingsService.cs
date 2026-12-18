using LaParola.Models;
using System;
using System.IO;
using System.Text.Json;

namespace LaParola.Services
{
    public class SettingsService
    {
        private const string SettingsFileName = "LaParola.ImpostazioniApp.json";
        private static string? _cachedFileSettings;
        private static string? _cachedCartellaDati;

        /// <summary>
        /// Gets the resolved settings file path. Evaluates environment once and caches result.
        /// </summary>
        public static string FileSettings => _cachedFileSettings ??= DetermineFileSettings();
        public static string CartellaDati => _cachedCartellaDati ??= DetermineCartellaDati();

        private readonly JsonSerializerOptions options = new() { WriteIndented = true };

        public AppSettings Load()
        {
            try
            {
                if (File.Exists(FileSettings))
                {
                    string json = File.ReadAllText(FileSettings);
                    AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings != null)
                    {
                        return settings;
                    }
                }
            }
            catch { }

            AppSettings fresh = new();
            Save(fresh);
            return fresh;
        }

        public void Save(AppSettings settings)
        {
            string json = JsonSerializer.Serialize(settings, options);

            try
            {
                string? dir = Path.GetDirectoryName(FileSettings);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(FileSettings, json);
            }
            catch
            {
                // Fallback to AppData if saving fails, updating the cache
                _cachedFileSettings = Path.Combine(GetAppDataPath(), SettingsFileName);
                Directory.CreateDirectory(Path.GetDirectoryName(_cachedFileSettings)!);
                File.WriteAllText(_cachedFileSettings, json);
            }
        }

        private static string DetermineCartellaDati()
        {
            string appFolder = AppContext.BaseDirectory;

            // Is AppContext.BaseDirectory writable? for example, portable application in a user-writable folder
            if (IsDirectoryWritable(appFolder))
            {
                _cachedCartellaDati = appFolder;
            }
            else
            {
                // Default fallback (nel caso di Program Files o altra cartella read-only)
                _cachedCartellaDati = GetAppDataPath();
            }
            return _cachedCartellaDati;
        }

        private static string DetermineFileSettings()
        {
            _cachedFileSettings = Path.Combine(Path.GetDirectoryName(CartellaDati) ?? "", SettingsFileName);
            return _cachedFileSettings;
        }

        public static string GetAppDataPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LaParola");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static bool IsDirectoryWritable(string dirPath)
        {
            try
            {
                string testFile = Path.Combine(dirPath, $".write_test_{Guid.NewGuid():N}");
                using (File.Create(testFile, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}