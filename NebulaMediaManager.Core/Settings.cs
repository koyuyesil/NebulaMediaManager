using System.Text.Json;

namespace NebulaMediaManager.Core;

public enum AppTheme { System, Light, Dark }

public sealed class Settings
{
    public string AcoustIdKey { get; set; } = "";
    public string TmdbKey { get; set; } = "";
    /// <summary>MusicBrainz anlamlı bir istemci adı ister; isteğe bağlı iletişim adresi eklenebilir.</summary>
    public string UserAgent { get; set; } = "MediaTagger/1.0";
    /// <summary>MP3'e ID3v2.3'ün yanında eski cihazlar için ID3v1 de yazar.</summary>
    public bool WriteId3v1 { get; set; }

    public AppTheme Theme { get; set; }
    /// <summary>Pencere kapatılınca uygulama tepside çalışmayı sürdürür.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>NEBULA_DATA ortam değişkeni testlerin kullanıcı ayarlarına dokunmamasını sağlar.</summary>
    private static string FilePath => Path.Combine(Environment.GetEnvironmentVariable("NEBULA_DATA") ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NebulaMediaManager"), "settings.json");

    public static Settings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
