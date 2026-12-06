using System.Security.Cryptography;
using System.Text.Json;

namespace ConnectivityManager;

/// <summary>Server list and credentials are saved encrypted with Windows DPAPI (current user only).</summary>
public static class Store
{
    static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ConnectivityManager");
    static string FilePath => Path.Combine(Dir, "servers.dat");
    static string CredPath => Path.Combine(Dir, "credentials.dat");

    public static List<ServerEntry> Load() => Read<ServerEntry>(FilePath);
    public static void Save(List<ServerEntry> list) => Write(FilePath, list);

    public static List<Credential> LoadCredentials() => Read<Credential>(CredPath);
    public static void SaveCredentials(List<Credential> list) => Write(CredPath, list);

    /// <summary>Deletes the saved (encrypted) server list and credentials.</summary>
    public static void Delete()
    {
        foreach (var p in new[] { FilePath, CredPath })
            try { if (File.Exists(p)) File.Delete(p); } catch { }
    }

    static List<T> Read<T>(string path)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var raw = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<List<T>>(raw) ?? new();
        }
        catch { return new(); }
    }

    static void Write<T>(string path, List<T> list)
    {
        Directory.CreateDirectory(Dir);
        var raw = JsonSerializer.SerializeToUtf8Bytes(list);
        File.WriteAllBytes(path, ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser));
    }
}
