using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <param name="Name">Örneğin "NVIDIA NVENC".</param>
/// <param name="Encoders">Kartın kodlayabildiği biçimler ve FFmpeg kodlayıcı adları.</param>
public sealed record GpuSupport(string Name, IReadOnlyDictionary<VideoCodec, string> Encoders)
{
    /// <summary>Kalite seçeneklerinin tamamını kabul etmeyen eski kartlardaki kodlayıcılar; en yalın seçeneklerle çalışırlar.</summary>
    public IReadOnlySet<string> Basic { get; init; } = new HashSet<string>();
}

public enum GpuVendor { Nvidia, Intel, Amd }

/// <summary>Videoyu kimin kodlayacağı. Auto: çalışan ilk kart, yoksa işlemci.</summary>
public enum EncodeOn { Auto, Processor, Nvidia, Intel, Amd }

/// <param name="Card">Windows'un gördüğü kart; yoksa null.</param>
/// <param name="Support">Kart kodlayamıyorsa null.</param>
/// <param name="Problem">Kodlayamama nedeni.</param>
/// <param name="Log">FFmpeg'in hata metni.</param>
public sealed record GpuStatus(GpuVendor Vendor, GraphicsCard? Card, GpuSupport? Support, string Problem = "", string Log = "");

/// <summary>Ekran kartıyla (NVIDIA, Intel, AMD) video kodlama.</summary>
public static class GpuEncoder
{
    // Sıra GpuVendor ile aynıdır.
    private static readonly (string Name, string Suffix)[] Vendors = [("NVIDIA NVENC", "_nvenc"), ("Intel Quick Sync", "_qsv"), ("AMD AMF", "_amf")];
    private static readonly TimeSpan ProbeLimit = TimeSpan.FromSeconds(30);

    public static bool Is(string encoder) => Vendors.Any(v => encoder.EndsWith(v.Suffix));
    public static string NameOf(GpuVendor vendor) => Vendors[(int)vendor].Name;
    public static string NameOf(string encoder) => Vendors.FirstOrDefault(v => encoder.EndsWith(v.Suffix)).Name ?? T("İşlemci");

    /// <summary>
    /// Kartın listede olması yetmez; sürücü eksik olabilir. Bu yüzden her markayla, gerçek işte kullanılacak
    /// seçeneklerle birkaç kare kodlanır. Üç marka için de durum döner.
    /// </summary>
    public static async Task<IReadOnlyList<GpuStatus>> DetectAsync(CancellationToken ct = default)
    {
        var cards = GraphicsCards.List();
        return await Task.WhenAll(Enum.GetValues<GpuVendor>().Select(v => ProbeAsync(v, cards.FirstOrDefault(c => c.Vendor == v), ct)));
    }

    private static async Task<GpuStatus> ProbeAsync(GpuVendor vendor, GraphicsCard? card, CancellationToken ct)
    {
        var (name, suffix) = Vendors[(int)vendor];
        var encoders = new Dictionary<VideoCodec, string>();
        var basic = new HashSet<string>();
        foreach (var (codec, prefix) in new[] { (VideoCodec.H264, "h264"), (VideoCodec.H265, "hevc"), (VideoCodec.Av1, "av1"), (VideoCodec.Vp9, "vp9") })
        {
            var encoder = prefix + suffix;
            if (codec == VideoCodec.Vp9 && vendor != GpuVendor.Intel) continue; // VP9'u yalnızca Intel kodlar
            var log = await TryAsync(encoder, false, ct);
            // İkinci deneme eski kartlar içindir; uykudan yeni uyanan dizüstü kartına da bir şans daha verir.
            if (log is not null)
            {
                if (await TryAsync(encoder, true, ct) is { } second) log += "\n" + second;
                else { basic.Add(encoder); log = null; }
            }
            if (log is null) encoders[codec] = encoder;
            // Video kodlayan her kart H.264 bilir.
            else if (codec == VideoCodec.H264) return new(vendor, card, null, card is null ? T("bu bilgisayarda bulunamadı") : Explain(log), log);
        }
        return new(vendor, card, new(name, encoders) { Basic = basic });
    }

    /// <returns>Çalıştıysa null, yoksa hata metni.</returns>
    private static async Task<string?> TryAsync(string encoder, bool basic, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(ProbeLimit); // takılan sürücü denetimi sonsuza dek bekletmesin
        try
        {
            var (_, log, exit) = await Ffmpeg.CaptureAsync(["-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=s=1280x720:r=24", "-frames:v", "5", "-c:v:0", encoder,
                .. Arguments("v:0", encoder, Job.DefaultCrf, Job.DefaultPreset, false, basic), "-f", "null", "-"], limit.Token);
            return exit == 0 ? null : log.Trim();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return T("Sürücü yanıt vermedi."); }
    }

    /// <summary>FFmpeg'in hata metninden, kullanıcının işine yarayan neden.</summary>
    public static string Explain(string log)
    {
        if (Regex.Match(log, @"minimum required Nvidia driver for nvenc is (\S+)") is { Success: true } m) return F($"sürücü eski; en az {m.Groups[1].Value} gerekli");
        if (log.Contains("required nvenc API version")) return T("sürücü eski; güncellemek gerekir");
        if (Regex.IsMatch(log, @"Cannot load \S+\.dll|DLL \S+ failed to open")) return T("sürücü eksik ya da kart video kodlamak için çok eski");
        if (log.Contains("MFX session")) return T("Intel sürücüsü yanıt vermedi; sürücü eski ya da tümleşik grafik BIOS'ta kapalı olabilir");
        if (log.Contains("No capable devices found")) return T("kart video kodlamayı desteklemiyor");
        // Kodlayıcının kendi satırı, peşinden gelen genel hatalardan daha açıklayıcıdır.
        var lines = log.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var line = lines.FirstOrDefault(l => Regex.IsMatch(l, @"^\[\w+_(nvenc|qsv|amf) @")) ?? lines.FirstOrDefault() ?? "";
        return Regex.Replace(line, @"^(\[[^\]]*\]\s*)+", "");
    }

    /// <summary>Seçime göre işlere verilecek kart; null ise işlemci kullanılır.</summary>
    public static GpuSupport? Pick(IEnumerable<GpuStatus> found, EncodeOn choice)
    {
        if (choice == EncodeOn.Processor) return null;
        var working = found.Where(s => s.Support is not null && (choice == EncodeOn.Auto || VendorOf(choice) == s.Vendor)).Select(s => s.Support!).ToList();
        // Birden çok kart varsa her biçimde ilk çalışan kullanılır.
        var best = working.SelectMany(w => w.Encoders.Select(e => (e.Key, e.Value, w.Name))).GroupBy(e => e.Key).Select(g => g.First()).ToList();
        return best.Count == 0 ? null : new(string.Join(" + ", best.Select(b => b.Name).Distinct()), best.ToDictionary(b => b.Key, b => b.Value))
            { Basic = working.SelectMany(w => w.Basic).ToHashSet() };
    }

    public static GpuVendor? VendorOf(EncodeOn choice) => choice switch
        { EncodeOn.Nvidia => GpuVendor.Nvidia, EncodeOn.Intel => GpuVendor.Intel, EncodeOn.Amd => GpuVendor.Amd, _ => null };

    /// <summary>Kalite x264 CRF ölçeğinden çevrilir. Ekran kartında aynı kalite biraz daha büyük dosya demektir.</summary>
    public static List<string> Arguments(string spec, string encoder, int crf, string preset, bool tenBit, bool basic = false)
    {
        var codec = Formats.CodecOf(encoder);
        int quality = crf + codec switch { VideoCodec.H265 => 2, VideoCodec.Av1 => 10, VideoCodec.Vp9 => 11, _ => 0 };
        var args = new List<string>();
        void Add(string name, string value) => args.AddRange([$"-{name}:{spec}", value]);

        if (basic)
        {
            if (encoder.EndsWith("_nvenc")) { Add("rc", "constqp"); Add("qp", quality.ToString()); }
            else if (encoder.EndsWith("_qsv")) Add("q", quality.ToString());
            else { Add("rc", "cqp"); Add("qp_i", quality.ToString()); Add("qp_p", quality.ToString()); }
            Add("pix_fmt", tenBit ? "p010le" : "nv12");
            return args;
        }
        if (encoder.EndsWith("_nvenc"))
        {
            Add("preset", preset switch { "veryfast" => "p2", "fast" => "p3", "slow" => "p6", "slower" => "p7", _ => "p5" });
            Add("tune", "hq"); Add("rc", "vbr"); Add("cq", quality.ToString()); Add("b", "0");
        }
        else if (encoder.EndsWith("_qsv"))
        {
            Add("preset", preset); Add("global_quality", quality.ToString());
        }
        else
        {
            Add("quality", preset switch { "veryfast" or "fast" => "speed", "slow" or "slower" => "quality", _ => "balanced" });
            // AV1'in niceleme ölçeği 0-255 arasıdır.
            int qp = codec == VideoCodec.Av1 ? quality * 4 : quality, step = codec == VideoCodec.Av1 ? 8 : 2;
            Add("rc", "cqp"); Add("qp_i", qp.ToString()); Add("qp_p", (qp + step).ToString());
        }
        // QSV'de level genel seçenektir ve tam sayı ister.
        if (codec == VideoCodec.H264) { Add("profile", "high"); Add("level", encoder.EndsWith("_qsv") ? "41" : "4.1"); }
        if (codec == VideoCodec.H265) Add("profile", tenBit ? "main10" : "main");
        Add("pix_fmt", tenBit ? "p010le" : "nv12");
        return args;
    }
}
