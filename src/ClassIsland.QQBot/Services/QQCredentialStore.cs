using System.Security.Cryptography;
using System.Text.Json;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

public sealed class QQCredentialStore
{
    private readonly string _path;
    private readonly object _sync = new();

    public QQCredentialStore(string configFolder)
    {
        Directory.CreateDirectory(configFolder);
        _path = Path.Combine(configFolder, "qqbot.credentials.json");
    }

    public QQBotCredentials? Load()
    {
        lock (_sync)
        {
            if (!File.Exists(_path)) return null;
            try
            {
                var data = JsonSerializer.Deserialize<StoredCredentials>(File.ReadAllText(_path));
                if (data is null || string.IsNullOrWhiteSpace(data.AppId) || string.IsNullOrWhiteSpace(data.ProtectedSecret)) return null;
                var encrypted = Convert.FromBase64String(data.ProtectedSecret);
                var secret = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                return new QQBotCredentials(data.AppId, System.Text.Encoding.UTF8.GetString(secret));
            }
            catch { return null; }
        }
    }

    public void Save(QQBotCredentials credentials)
    {
        if (!credentials.IsValid) throw new ArgumentException("AppID 和 AppSecret 均不能为空。", nameof(credentials));
        lock (_sync)
        {
            var encrypted = ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(credentials.AppSecret), null, DataProtectionScope.CurrentUser);
            var data = new StoredCredentials(credentials.AppId.Trim(), Convert.ToBase64String(encrypted));
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, _path, true);
        }
    }

    private sealed record StoredCredentials(string AppId, string ProtectedSecret);
}
