namespace NebulaMediaManager.Core;

/// <param name="Name">Örneğin "NVIDIA NVENC".</param>
/// <param name="Encoders">Kartın kodlayabildiği biçimler ve FFmpeg kodlayıcı adları.</param>
public sealed record GpuSupport(string Name, IReadOnlyDictionary<VideoCodec, string> Encoders);

/// <summary>Ekran kartıyla (NVIDIA, Intel, AMD) video kodlama.</summary>
public static class GpuEncoder
{
    private static readonly (string Name, string Suffix)[] Vendors = [("NVIDIA NVENC", "_nvenc"), ("Intel Quick Sync", "_qsv"), ("AMD AMF", "_amf")];

    public static bool Is(string encoder) => Vendors.Any(v => encoder.EndsWith(v.Suffix));

    /// <summary>
    /// Kartın listede olması yetmez; sürücü eksik olabilir. Bu yüzden gerçek işte kullanılacak seçeneklerle
    /// birkaç kare kodlanır ve yalnızca başaran kodlayıcılar döner. Hiçbiri çalışmazsa null.
    /// </summary>
    public static async Task<GpuSupport?> DetectAsync(CancellationToken ct = default)
    {
        var found = await Task.WhenAll(Vendors.Select(async v =>
        {
            var working = new List<(VideoCodec Codec, string Encoder, string Vendor)>();
            foreach (var (codec, prefix) in new[] { (VideoCodec.H264, "h264"), (VideoCodec.H265, "hevc"), (VideoCodec.Av1, "av1"), (VideoCodec.Vp9, "vp9") })
            {
                var encoder = prefix + v.Suffix;
                if (codec == VideoCodec.Vp9 && v.Suffix != "_qsv") continue; // VP9'u yalnızca Intel kodlar
                if (await WorksAsync(encoder, ct)) working.Add((codec, encoder, v.Name));
                else if (codec == VideoCodec.H264) break; // video kodlayan her kart H.264 bilir
            }
            return working;
        }));
        // Birden çok kart varsa her biçimde ilk çalışan kullanılır.
        var best = found.SelectMany(f => f).GroupBy(f => f.Codec).Select(g => g.First()).ToList();
        return best.Count == 0 ? null : new(string.Join(" + ", best.Select(b => b.Vendor).Distinct()), best.ToDictionary(b => b.Codec, b => b.Encoder));
    }

    private static async Task<bool> WorksAsync(string encoder, CancellationToken ct) => (await Ffmpeg.CaptureAsync(["-loglevel", "error",
        "-f", "lavfi", "-i", "testsrc2=s=1280x720:r=24", "-frames:v", "5", "-c:v:0", encoder,
        .. Arguments("v:0", encoder, Job.DefaultCrf, Job.DefaultPreset, false), "-f", "null", "-"], ct)).ExitCode == 0;

    /// <summary>Kalite x264 CRF ölçeğinden çevrilir. Ekran kartında aynı kalite biraz daha büyük dosya demektir.</summary>
    public static List<string> Arguments(string spec, string encoder, int crf, string preset, bool tenBit)
    {
        var codec = Formats.CodecOf(encoder);
        int quality = crf + codec switch { VideoCodec.H265 => 2, VideoCodec.Av1 => 10, VideoCodec.Vp9 => 11, _ => 0 };
        var args = new List<string>();
        void Add(string name, string value) => args.AddRange([$"-{name}:{spec}", value]);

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
