using System.Globalization;

namespace NebulaFastVideoEncoder.Core;

public enum CompatibilityStatus { Universal, FixWithoutEncoding, Partial, EncodeRecommended }

/// <param name="Dxva">Video, eski ekran kartlarında bile donanımla (DXVA) çözülebilir.</param>
/// <param name="Web">Dosya güncel tarayıcılarda doğrudan oynar.</param>
public sealed record Compatibility(CompatibilityStatus Status, IReadOnlyList<string> Reasons,
    bool EncodeVideo, bool EncodeAudio, bool FixLevel, bool Dxva, bool Web);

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
        bool fixLevel = false, dxva = false;
        var video = file.Video;

        if (video is null)
        {
            foreach (var a in file.Of(StreamType.Audio).Where(a => a.Format is not ("AAC" or "MP3")).DistinctBy(a => a.Format))
                partial.Add(F($"{a.Format} ses bazı oynatıcılarda çalışmaz"));
            return Result();
        }

        switch (video.Format)
        {
            case "AVC":
                CheckAvc(video, encode);
                // Geçmeli görüntü yeniden kodlanmalı, ama DXVA onu da çözer.
                dxva = encode.Count == 0;
                if (video.Interlaced) encode.Add(T("Geçmeli (interlaced) görüntü"));
                if (encode.Count == 0 && video.Level > 4.1)
                {
                    // Bazı oynatıcılar etikete bakıp DXVA'yı kapatır.
                    (fixLevel, dxva) = (true, false);
                    var level = video.Level.ToString("0.0", CultureInfo.InvariantCulture);
                    fix.Add(F($"Level etiketi {level}, akış ise 4.1 sınırlarına uyuyor"));
                }
                break;
            case "HEVC" or "AV1" or "VP9" or "VP8":
                partial.Add(F($"{video.Format} video yalnızca destekleyen cihazlarda çalışır"));
                if (video.Interlaced) encode.Add(T("Geçmeli (interlaced) görüntü"));
                break;
            default:
                encode.Add(F($"{video.Format} eski veya az desteklenen bir video biçimi"));
                break;
        }

        bool encodeAudio = false;
        foreach (var a in file.Of(StreamType.Audio))
        {
            if (a.Format == "AAC" && a.Profile is "" or "LC") continue;
            encodeAudio |= a.Format != "AAC";
            var format = $"{a.Format} {a.Profile}".Trim();
            var text = F($"{format} ses bazı oynatıcılarda çalışmaz");
            if (!partial.Contains(text)) partial.Add(text);
        }
        if (file.ContainerFormat is not ("MPEG-4" or "MP4")) fix.Add(F($"Taşıyıcı {file.ContainerFormat}, MP4 önerilir"));
        return Result(encodeAudio);

        Compatibility Result(bool audio = false) => new(
            encode.Count > 0 ? CompatibilityStatus.EncodeRecommended
            : partial.Count > 0 ? CompatibilityStatus.Partial
            : fix.Count > 0 ? CompatibilityStatus.FixWithoutEncoding
            : CompatibilityStatus.Universal,
            [.. encode, .. partial, .. fix], encode.Count > 0, audio, fixLevel, dxva, PlaysInBrowser(file));
    }

    /// <summary>Chrome, Edge, Firefox ve Safari'nin güncel sürümlerinin ortak kümesi. HEVC her tarayıcıda olmadığı için sayılmaz.</summary>
    private static bool PlaysInBrowser(MediaFile file)
    {
        var video = file.Video;
        var audio = file.Of(StreamType.Audio).ToList();
        bool All(params string[] formats) => audio.All(a => formats.Contains(a.Format));
        if (video is null) return file.ContainerFormat switch
        {
            "MPEG Audio" => All("MP3"), "MPEG-4" or "MP4" => All("AAC"), "Ogg" => All("Opus", "Vorbis"), "FLAC" => true, _ => false,
        };
        if (video.Interlaced || video.Chroma is not ("" or "4:2:0")) return false;
        return file.ContainerFormat switch
        {
            "WebM" => video.Format is "VP8" or "VP9" or "AV1" && All("Opus", "Vorbis"),
            // MediaInfo .mov dosyasına da MPEG-4 der; onu her tarayıcı açmaz.
            "MPEG-4" or "MP4" => !file.Path.EndsWith(".mov", StringComparison.OrdinalIgnoreCase) && All("AAC", "MP3", "Opus") &&
                (video.Format is "AVC" && video.BitDepth <= 8 || video.Format is "VP9" or "AV1"),
            _ => false,
        };
    }

    private static void CheckAvc(MediaStream v, List<string> reasons)
    {
        if (v.BitDepth > 8) reasons.Add(F($"{v.BitDepth}-bit H.264: DXVA desteklemez"));
        if (v.Chroma is not ("" or "4:2:0")) reasons.Add(F($"Renk örneklemesi {v.Chroma}, 4:2:0 olmalı"));
        if (v.BitDepth <= 8 && v.Chroma is "" or "4:2:0" &&
            !(v.Profile is "" or "High" or "Main" or "Baseline" or "Constrained Baseline" or "Progressive High" or "Constrained High"))
            reasons.Add(F($"{v.Profile} profili yaygın desteklenmez"));
        if (v.Macroblocks > MaxFrameMacroblocks) reasons.Add(F($"{v.Width}x{v.Height}, level 4.1 sınırını aşıyor"));
        else
        {
            if (v.Refs > MaxRefs(v)) reasons.Add(F($"{v.Refs} referans kare, bu çözünürlükte en fazla {MaxRefs(v)} olmalı"));
            if (v.Macroblocks * v.Fps > MaxMacroblocksPerSecond)
                reasons.Add(F($"{v.Height}p {v.Fps:0.##} fps, level 4.1 sınırını aşıyor"));
        }
        if (v.BitRate > MaxBitRate) reasons.Add(F($"{v.BitRate / 1_000_000} Mb/s bit hızı, level 4.1 sınırını aşıyor"));
    }
}
