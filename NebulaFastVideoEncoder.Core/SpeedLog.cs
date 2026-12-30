using System.Text.Json;
using System.Text.Json.Serialization;

namespace NebulaFastVideoEncoder.Core;

/// <summary>Bir video kodlamasının ölçümü. Süre yalnızca kodlamayı kapsar; doğrulama ve başarısız kart denemesi sayılmaz.</summary>
public sealed record SpeedEntry(DateTime Time, string File, string Encoder, int Width, int Height, double Fps, double VideoSeconds, double Seconds,
    int Crf, string Preset, long SourceBytes, long OutputBytes)
{
    [JsonIgnore] public double FramesPerSecond => VideoSeconds * Fps / Math.Max(Seconds, 0.001);
    /// <summary>Gerçek zamana göre: 2 ise bir dakikalık video yarım dakikada kodlanmıştır.</summary>
    [JsonIgnore] public double Speed => VideoSeconds / Math.Max(Seconds, 0.001);
    [JsonIgnore] public string Method => GpuEncoder.NameOf(Encoder);
}

/// <summary>Kodlama hızlarının kalıcı kaydı; kartları ve ayarları sonradan karşılaştırmak için.</summary>
public static class SpeedLog
{
    private const int Limit = 500;
    private static string FilePath => Path.Combine(Settings.Folder, "speed.json");

    public static List<SpeedEntry> Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<List<SpeedEntry>>(File.ReadAllText(FilePath)) ?? [] : []; }
        catch (JsonException) { return []; }
    }

    public static void Add(SpeedEntry entry) => Save([.. Load().TakeLast(Limit - 1), entry]);

    public static void Clear() => File.Delete(FilePath);

    private static void Save(List<SpeedEntry> entries)
    {
        Directory.CreateDirectory(Settings.Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(entries));
    }

    /// <summary>Sekmeyle ayrılmış tablo; Excel'e doğrudan yapışır.</summary>
    public static string Table(IEnumerable<SpeedEntry> entries) => string.Join("\r\n", entries
        .Select(e => string.Join('\t', $"{e.Time:g}", e.File, e.Method, e.Encoder, $"{e.Width}×{e.Height}", $"{e.FramesPerSecond:0.0}", $"{e.Speed:0.00}", $"{e.Seconds:0.0}",
            e.Crf, e.Preset, $"{e.SourceBytes / 1048576.0:0.0}", $"{e.OutputBytes / 1048576.0:0.0}"))
        .Prepend(string.Join('\t', T("Tarih"), T("Dosya"), T("Kodlayan"), T("Kodlayıcı"), T("Boyut"), "fps", T("Hız (×)"), T("Süre (sn)"), "CRF", T("Hız ayarı"), T("Kaynak (MB)"), T("Çıktı (MB)"))));
}
