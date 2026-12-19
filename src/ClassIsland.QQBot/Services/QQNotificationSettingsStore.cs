using System.Text.Json;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

/// <summary>Stores notification filters separately from the encrypted bot credentials.</summary>
public sealed class QQNotificationSettingsStore
{
    private readonly string _path;
    private readonly object _sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public QQNotificationSettingsStore(string configFolder)
    {
        Directory.CreateDirectory(configFolder);
        _path = Path.Combine(configFolder, "qqbot.preferences.json");
    }

    public QQBotPreferences Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_path)) return new QQBotPreferences();
                return JsonSerializer.Deserialize<QQBotPreferences>(File.ReadAllText(_path)) ?? new QQBotPreferences();
            }
            catch
            {
                return new QQBotPreferences();
            }
        }
    }

    public void Save(QQBotPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        lock (_sync)
        {
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(preferences, JsonOptions));
            File.Move(temporary, _path, true);
        }
    }
}
