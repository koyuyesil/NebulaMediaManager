using System.Text.Json;
using System.Text.Json.Serialization;

namespace NebulaFastVideoEncoder.Core;

public enum AppTheme { System, Light, Dark }

public sealed class Settings
{
    public string AcoustIdKey { get; set; } = "";
    public string TmdbKey { get; set; } = "";
    /// <summary>MusicBrainz anlamlı bir istemci adı ister; isteğe bağlı iletişim adresi eklenebilir.</summary>
    public string UserAgent { get; set; } = "MediaTagger/1.0";
    /// <summary>MP3'e ID3v2.3'ün yanında eski cihazlar için ID3v1 de yazar.</summary>
    public bool WriteId3v1 { get; set; }

    /// <summary>Boşsa çıktı, kaynağın yanına yazılır.</summary>
    public string OutputFolder { get; set; } = "";
    public string NameTemplate { get; set; } = OutputName.Default;
    /// <summary>Dosyada düzenin istediği etiketler yoksa.</summary>
    public string NameFallback { get; set; } = OutputName.Default;
    /// <summary>Dönüştürülmeyen ses dosyalarının kendisi de düzene göre yeniden adlandırılır.</summary>
    public bool RenameTagged { get; set; }
    public List<CustomFormat> CustomFormats { get; set; } = [];

    /// <summary>Lisanslar ilk açılışta bir kez gösterilir.</summary>
    public bool LicensesShown { get; set; }
    public AppTheme Theme { get; set; }
    /// <summary>İki harfli dil kodu; boşsa Windows'un dili.</summary>
    public string Language { get; set; } = "";
    public EncodeOn EncodeOn { get; set; }
    /// <summary>Önceki sürümün aç/kapa ayarı; yalnızca okunur.</summary>
    public bool UseGpu { set { if (!value) EncodeOn = EncodeOn.Processor; } }
    /// <summary>Pencere kapatılınca uygulama tepside çalışmayı sürdürür.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>NEBULA_DATA ortam değişkeni testlerin kullanıcı ayarlarına dokunmamasını sağlar.</summary>
    internal static string Folder => Environment.GetEnvironmentVariable("NEBULA_DATA") ?? (_folder ??=
        ImportOld(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NebulaMediaManager", "NebulaFastVideoEncoder"));
    private static string? _folder;

    /// <summary>
    /// Uygulamanın adı değişti: yeni klasör yoksa eski ayarlar, hız kayıtları ve FFmpeg kopyalanır.
    /// Eski klasöre dokunulmaz, çünkü eski sürüm hâlâ kurulu ve açık olabilir.
    /// </summary>
    public static string ImportOld(string root, string oldName, string newName)
    {
        string old = Path.Combine(root, oldName), folder = Path.Combine(root, newName), temp = folder + ".aktarma";
        if (Directory.Exists(folder) || !Directory.Exists(old)) return folder;
        try
        {
            // Önce yan klasöre kopyalanır; yarıda kalan kopya tamamlanmış sanılmaz.
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            foreach (var file in Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(temp, Path.GetRelativePath(old, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
            if (Directory.Exists(temp)) Directory.Move(temp, folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // aktarılamazsa varsayılan ayarlarla açılır
        return folder;
    }
    private static string FilePath => Path.Combine(Folder, "settings.json");

    // Seçenekler adıyla saklanır; ileride araya yenisi eklenince kayıtlı biçimler bozulmaz.
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }
}
