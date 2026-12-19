using System.Text.Json;

namespace ClassIsland.QQBot.Services;

/// <summary>Stores user-selected display names keyed by QQ OpenID.</summary>
public sealed class QQIdentityStore
{
    private readonly string _path;
    private readonly object _sync = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public QQIdentityStore(string configFolder)
    {
        Directory.CreateDirectory(configFolder);
        _path = Path.Combine(configFolder, "qqbot.identities.json");
    }

    public string? GetDisplayName(string openId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(openId);
        lock (_sync)
        {
            var entries = LoadCore();
            return entries.TryGetValue(openId, out var name) ? name : null;
        }
    }

    public void SetDisplayName(string openId, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(openId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        var name = displayName.Trim();
        if (name.Length is < 1 or > 20)
            throw new ArgumentException("称呼长度必须为 1 至 20 个字符。", nameof(displayName));
        if (name.Any(char.IsControl))
            throw new ArgumentException("称呼不能包含控制字符。", nameof(displayName));

        lock (_sync)
        {
            var entries = LoadCore();
            entries[openId] = name;
            SaveCore(entries);
        }
    }

    private Dictionary<string, string> LoadCore()
    {
        try
        {
            if (!File.Exists(_path)) return new(StringComparer.Ordinal);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path))
                ?? new(StringComparer.Ordinal);
        }
        catch
        {
            return new(StringComparer.Ordinal);
        }
    }

    private void SaveCore(Dictionary<string, string> entries)
    {
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(entries, Options));
        File.Move(temporary, _path, true);
    }
}
