using System;
using System.IO;
using System.Text.Json;
using AdminTool.Configuration;

namespace AdminTool.Configuration
{
    public static class SettingsManager
    {
        private static readonly string _configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static AppSettings Load()
        {
            if (!File.Exists(_configPath))
            {
                var defaults = new AppSettings();
                Save(defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(_configPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                return settings ?? new AppSettings();
            }
            catch (Exception)
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var tempPath = _configPath + ".tmp";
            try
            {
                var json = JsonSerializer.Serialize(settings, _jsonOptions);
                File.WriteAllText(tempPath, json);
                File.Replace(tempPath, _configPath, null);
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
                throw;
            }
        }

        public static string Validate(AppSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.Connection.ServerAddress))
                return "服务地址不能为空";

            if (!Uri.IsWellFormedUriString(settings.Connection.ServerAddress, UriKind.Absolute))
                return "服务地址格式不正确，请输入完整的URL";

            if (string.IsNullOrWhiteSpace(settings.AdminCredentials.AppId))
                return "AppId 不能为空";

            if (string.IsNullOrWhiteSpace(settings.AdminCredentials.AppSecret))
                return "AppSecret 不能为空";

            return string.Empty;
        }
    }
}
