using System.Globalization;

namespace NebulaMediaManager.Core;

public enum CompatibilityStatus { Approved, FixWithoutEncoding, Partial, EncodeRecommended }

public sealed record Compatibility(CompatibilityStatus Status, IReadOnlyList<string> Reasons,
    bool EncodeVideo, bool EncodeAudio, bool FixLevel);

/// <summary>Yaygın oynatıcı ve DXVA uyumluluğu: MP4 + H.264 High@4.1 8-bit 4:2:0 + AAC-LC.</summary>
public static class CompatibilityChecker
{
    // H.264 level 4.1 sınırları (ITU-T H.264 Tablo A-1, High profil bit hızı çarpanı 1.25)
    public const int MaxFrameMacroblocks = 8192;
    public const int MaxMacroblocksPerSecond = 245760;
    public const int MaxDpbMacroblocks = 32768;
    public const int MaxBitRate = 62_500_000;

    public static int MaxRefs(MediaStream v) => Math.Clamp(MaxDpbMacroblocks / Math.Max(1, v.Macroblocks), 1, 16);

    public static Compatibility Check(MediaFile file)
    {
        List<string> encode = [], partial = [], fix = [];
        bool fixLevel = false;
        var video = file.Video;

        if (video is null)
        {
            foreach (var a in file.Of(StreamType.Audio).Where(a => a.Format is not ("AAC" or "MP3")).DistinctBy(a => a.Format))
                partial.Add($"{a.Format} ses bazı oynatıcılarda çalışmaz");
            return Result();
        }

        switch (video.Format)
        {
            case "AVC":
                CheckAvc(video, encode);
                if (encode.Count == 0 && video.Level > 4.1)
                {
                    fixLevel = true;
                    fix.Add($"Level etiketi {video.Level.ToString("0.0", CultureInfo.InvariantCulture)}, akış ise 4.1 sınırlarına uyuyor");
                }
                break;
            case "HEVC" or "AV1" or "VP9" or "VP8":
                partial.Add($"{video.Format} video yalnızca destekleyen cihazlarda çalışır");
                if (video.Interlaced) encode.Add("Interlaced (geçmeli) görüntü");
                break;
            default:
                encode.Add($"{video.Format} eski veya az desteklenen bir video biçimi");
                break;
        }

        bool encodeAudio = false;
        foreach (var a in file.Of(StreamType.Audio))
        {
            if (a.Format == "AAC" && a.Profile is "" or "LC") continue;
            encodeAudio |= a.Format != "AAC";
            var text = $"{a.Format} {a.Profile}".Trim() + " ses bazı oynatıcılarda çalışmaz";
            if (!partial.Contains(text)) partial.Add(text);
        }
        if (file.ContainerFormat is not ("MPEG-4" or "MP4")) fix.Add($"Taşıyıcı {file.ContainerFormat}, MP4 önerilir");
        return Result(encodeAudio);

        Compatibility Result(bool audio = false) => new(
            encode.Count > 0 ? CompatibilityStatus.EncodeRecommended
            : partial.Count > 0 ? CompatibilityStatus.Partial
            : fix.Count > 0 ? CompatibilityStatus.FixWithoutEncoding
            : CompatibilityStatus.Approved,
            [.. encode, .. partial, .. fix], encode.Count > 0, audio, fixLevel);
    }

    private static void CheckAvc(MediaStream v, List<string> reasons)
    {
        if (v.BitDepth > 8) reasons.Add($"{v.BitDepth}-bit H.264: DXVA desteklemez");
        if (v.Chroma is not ("" or "4:2:0")) reasons.Add($"Renk örneklemesi {v.Chroma}, 4:2:0 olmalı");
        if (v.BitDepth <= 8 && v.Chroma is "" or "4:2:0" &&
            !(v.Profile is "" or "High" or "Main" or "Baseline" or "Constrained Baseline" or "Progressive High" or "Constrained High"))
            reasons.Add($"{v.Profile} profili yaygın desteklenmez");
        if (v.Macroblocks > MaxFrameMacroblocks) reasons.Add($"{v.Width}x{v.Height}, level 4.1 sınırını aşıyor");
        else
        {
            if (v.Refs > MaxRefs(v)) reasons.Add($"{v.Refs} referans kare, bu çözünürlükte en fazla {MaxRefs(v)} olmalı");
            if (v.Macroblocks * v.Fps > MaxMacroblocksPerSecond)
                reasons.Add($"{v.Height}p {v.Fps.ToString("0.##", CultureInfo.InvariantCulture)} fps, level 4.1 sınırını aşıyor");
        }
        if (v.BitRate > MaxBitRate) reasons.Add($"{v.BitRate / 1_000_000} Mb/s bit hızı, level 4.1 sınırını aşıyor");
        if (v.Interlaced) reasons.Add("Interlaced (geçmeli) görüntü");
    }
}
