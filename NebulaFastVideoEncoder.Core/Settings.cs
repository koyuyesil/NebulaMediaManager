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
    private static readonly string? TestFolder = Environment.GetEnvironmentVariable("NEBULA_DATA");
    /// <summary>Önceki sürümlerin klasörü; içindekiler ilk açılışta taşınır.</summary>
    private static readonly string OldFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NebulaFastVideoEncoder");
    /// <summary>Büyük olduğu ve başka programlar da kullanabildiği için kullanıcı klasöründe durur.</summary>
    internal static string FfmpegFolder { get; } = TestFolder is null
        ? MoveFfmpeg(Path.Combine(OldFolder, "ffmpeg"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ffmpeg"))
        : Path.Combine(TestFolder, "ffmpeg");
    // FFmpeg'den sonra gelir: o taşınamadıysa eski klasör yerinde kalır.
    internal static string Folder { get; } = TestFolder ??
        (Directory.Exists(Path.Combine(OldFolder, "ffmpeg")) ? OldFolder : Nebula.Common.DataFolder.Open("FastVideoEncoder", OldFolder));
    private static string FilePath => Path.Combine(Folder, "settings.json");

    // Seçenekler adıyla saklanır; ileride araya yenisi eklenince kayıtlı biçimler bozulmaz.
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <returns>FFmpeg'in bulunduğu klasör; taşınamazsa eskisi.</returns>
    internal static string MoveFfmpeg(string from, string to)
    {
        if (!Directory.Exists(from)) return to;
        try
        {
            Directory.CreateDirectory(to);
            foreach (var file in new[] { "LICENSE.txt", "ffmpeg.exe" })
            {
                string source = Path.Combine(from, file), target = Path.Combine(to, file);
                if (File.Exists(source) && !File.Exists(target)) File.Move(source, target);
            }
            Directory.Delete(from, true);
            return to;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return File.Exists(Path.Combine(to, "ffmpeg.exe")) ? to : from;
        }
    }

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
