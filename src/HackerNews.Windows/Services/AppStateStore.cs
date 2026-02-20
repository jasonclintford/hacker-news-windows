using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using HackerNews.Windows.Models;

namespace HackerNews.Windows.Services;

public static class AppStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly string BaseDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HackerNews.Windows");

    private static readonly string StatePath = Path.Combine(BaseDirectory, "appstate.json");
    private static readonly string SessionPath = Path.Combine(BaseDirectory, "session.bin");

    public static AppState LoadState()
    {
        try
        {
            EnsureDirectory();
            if (!File.Exists(StatePath))
            {
                return new AppState();
            }

            var json = File.ReadAllText(StatePath);
            return JsonSerializer.Deserialize<AppState>(json, JsonOptions) ?? new AppState();
        }
        catch
        {
            return new AppState();
        }
    }

    public static void SaveState(AppState state)
    {
        EnsureDirectory();
        var json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(StatePath, json);
    }

    public static void SaveSession(AuthSession session)
    {
        EnsureDirectory();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(session, JsonOptions);
        var protectedBytes = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(SessionPath, protectedBytes);
    }

    public static AuthSession? LoadSession()
    {
        try
        {
            if (!File.Exists(SessionPath))
            {
                return null;
            }

            var protectedBytes = File.ReadAllBytes(SessionPath);
            var bytes = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<AuthSession>(bytes, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public static void DeleteSession()
    {
        if (File.Exists(SessionPath))
        {
            File.Delete(SessionPath);
        }
    }

    private static void EnsureDirectory()
    {
        if (!Directory.Exists(BaseDirectory))
        {
            Directory.CreateDirectory(BaseDirectory);
        }
    }
}

