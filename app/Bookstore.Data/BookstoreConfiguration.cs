using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace BobsBookstoreClassic.Data
{
    public sealed class BookstoreConfiguration
    {
        private static BookstoreConfiguration _instance = new BookstoreConfiguration();

        private readonly Dictionary<string, string> _appSettings = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _connectionStrings = new Dictionary<string, string>();

        private BookstoreConfiguration() { }

        /// <summary>
        /// Initializes BookstoreConfiguration from ASP.NET Core IConfiguration.
        /// Call this once at application startup before any GetSetting calls.
        /// </summary>
        public static void Initialize(IConfiguration configuration)
        {
            var instance = new BookstoreConfiguration();

            // Load all flat config values (handles keys like "Services/Authentication")
            foreach (var kvp in configuration.AsEnumerable())
            {
                if (kvp.Value != null)
                {
                    instance._appSettings[kvp.Key] = kvp.Value;
                    // Also store with colon replaced by slash for compatibility with "Services/X" style keys
                    var slashKey = kvp.Key.Replace(":", "/");
                    if (slashKey != kvp.Key)
                        instance._appSettings[slashKey] = kvp.Value;
                }
            }

            // Load connection strings explicitly
            var connectionStrings = configuration.GetSection("ConnectionStrings");
            foreach (var item in connectionStrings.GetChildren())
            {
                if (item.Value != null)
                    instance._connectionStrings[item.Key] = item.Value;
            }

            // Allow environment variable overrides (env vars use _ instead of / or :)
            foreach (var key in instance._appSettings.Keys.ToList())
            {
                var envKey = key.Replace("/", "_").Replace(":", "_");
                var envValue = Environment.GetEnvironmentVariable(envKey);
                if (envValue != null)
                    instance._appSettings[key] = envValue;
            }

            // Check for direct env var overrides for connection strings
            foreach (var key in instance._connectionStrings.Keys.ToList())
            {
                var envKey = $"ConnectionStrings_{key}";
                var envValue = Environment.GetEnvironmentVariable(envKey);
                if (envValue != null)
                    instance._connectionStrings[key] = envValue;
            }

            _instance = instance;
        }

        public static void AddSetting(string key, string value)
        {
            _instance._appSettings[key] = value;
        }

        public static string GetSetting(string key)
        {
            return _instance._appSettings.TryGetValue(key, out var value) ? value : null;
        }

        public static T GetSetting<T>(string key)
        {
            var value = _instance._appSettings.TryGetValue(key, out var v) ? v : null;
            if (value == null) return default;
            return (T)Convert.ChangeType(value, typeof(T));
        }

        public static void AddConnectionString(string key, string value)
        {
            _instance._connectionStrings[key] = value;
        }

        public static string GetConnectionString(string key)
        {
            return _instance._connectionStrings.TryGetValue(key, out var value) ? value : null;
        }
    }
}
