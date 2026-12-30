using System.Globalization;
using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <summary>MediaInfo raporunu FFmpeg akış numaralarıyla birleştirir ve yandaki altyazıları bulur.</summary>
public static partial class MediaAnalyzer
{
    [GeneratedRegex(@"^\s+Stream #0:(\d+)(?:\[0x[0-9a-f]+\])?(?:\([^)]*\))?: (Video|Audio|Subtitle|Attachment|Data)(.*)$",
        RegexOptions.Multiline)]
    private static partial Regex StreamLine();

    public static async Task<MediaFile> AnalyzeAsync(string path, CancellationToken ct = default)
    {
        path = Path.GetFullPath(path);
        var tracks = await Task.Run(() => MediaInfoNative.ReadTracks(path), ct);
        // Çıkış dosyası verilmediği için ffmpeg hata koduyla biter; yalnızca akış listesi okunur.
        var probe = (await Ffmpeg.CaptureAsync(["-i", path], ct)).Log;

        var indexes = new Dictionary<string, List<int>>
            { ["Video"] = [], ["Audio"] = [], ["Subtitle"] = [], ["Attachment"] = [], ["Data"] = [] };
        int cover = -1;
        bool coverPng = false;
        foreach (Match m in StreamLine().Matches(probe))
        {
            int index = int.Parse(m.Groups[1].Value);
            if (m.Groups[3].Value.Contains("(attached pic)"))
            {
                if (cover < 0) (cover, coverPng) = (index, m.Groups[3].Value.Contains("png"));
            }
            else indexes[m.Groups[2].Value].Add(index);
        }

        var general = tracks.FirstOrDefault(t => Get(t, "@type") == "General") ?? [];
        var streams = new List<MediaStream>();
        Add(StreamType.Video, "Video", indexes["Video"]);
        Add(StreamType.Audio, "Audio", indexes["Audio"]);
        Add(StreamType.Subtitle, "Text", indexes["Subtitle"]);
        if (streams.Count == 0) throw new InvalidDataException(T("Dosyada video, ses veya altyazı bulunamadı."));
        streams.AddRange(FindExternalSubtitles(path));

        return new MediaFile
        {
            Path = path,
            ContainerFormat = Get(general, "Format"),
            Duration = TimeSpan.FromSeconds(Number(general, "Duration")),
            Tags = ReadTags(general),
            Streams = streams,
            CoverIndex = cover,
            CoverIsPng = coverPng,
            AttachmentCount = indexes["Attachment"].Count,
            ChapterCount = ChapterLine().Count(probe),
        };

        void Add(StreamType type, string trackType, List<int> ffmpegIndexes)
        {
            // Video içine gömülü kapalı altyazılar (EIA-608) ayrı bir FFmpeg akışı değildir.
            var list = tracks.Where(t => Get(t, "@type") == trackType &&
                !Get(t, "MuxingMode").Contains("A/53") && !Get(t, "MuxingMode").Contains("SCTE")).ToList();
            for (int i = 0; i < Math.Min(list.Count, ffmpegIndexes.Count); i++)
                streams.Add(ToStream(list[i], type, ffmpegIndexes[i], i));
        }
    }

    [GeneratedRegex(@"^\s+Chapter #0:\d+: start", RegexOptions.Multiline)]
    private static partial Regex ChapterLine();

    private static MediaStream ToStream(Dictionary<string, string> t, StreamType type, int index, int typeIndex)
    {
        var format = Get(t, "Format");
        var profile = Get(t, "Format_Profile");
        if (type == StreamType.Audio && format == "MPEG Audio" && profile == "Layer 3") format = "MP3";
        if (type == StreamType.Audio && format == "AAC") profile = Get(t, "Format_AdditionalFeatures");
        if (type == StreamType.Subtitle && format is "UTF-8" or "S_TEXT/UTF8") format = "SubRip";
        return new MediaStream
        {
            Type = type, Index = index, TypeIndex = typeIndex, Format = format, Profile = profile,
            Level = Number(t, "Format_Level"),
            BitDepth = (int)Number(t, "BitDepth"),
            Chroma = Get(t, "ChromaSubsampling"),
            Width = (int)Number(t, "Width"),
            Height = (int)Number(t, "Height"),
            Fps = Number(t, "FrameRate"),
            Refs = (int)Number(t, "Format_Settings_RefFrames"),
            Interlaced = Get(t, "ScanType") is "Interlaced" or "MBAFF",
            Hdr = Get(t, "HDR_Format") != "" || Get(t, "transfer_characteristics") is "PQ" or "HLG",
            BitRate = (long)Math.Max(Number(t, "BitRate"), Number(t, "BitRate_Maximum")),
            Channels = (int)Number(t, "Channels"),
            Title = Get(t, "Title"),
            Language = Languages.Normalize(Get(t, "Language")),
            Default = Get(t, "Default") == "Yes",
            Forced = Get(t, "Forced") == "Yes",
            EncoderSettings = Get(t, "Encoded_Library_Settings"),
        };
    }

    private static Dictionary<string, string> ReadTags(Dictionary<string, string> g)
    {
        var tags = new Dictionary<string, string>();
        Put("title", Get(g, "Title") is { Length: > 0 } title ? title : Get(g, "Track"));
        Put("artist", Get(g, "Performer"));
        Put("album", Get(g, "Album"));
        Put("date", Get(g, "Recorded_Date"));
        Put("genre", Get(g, "Genre"));
        Put("track", Get(g, "Track_Position"));
        Put("comment", Get(g, "Comment"));
        return tags;

        void Put(string key, string value) { if (value != "") tags[key] = value; }
    }

    /// <summary>film.mkv için film.srt, film.tr.srt, film.tr.forced.ass gibi dosyalar.</summary>
    private static IEnumerable<MediaStream> FindExternalSubtitles(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(path)!).Order())
        {
            var format = Path.GetExtension(file).ToLowerInvariant() switch
                { ".srt" => "SubRip", ".ass" => "ASS", ".ssa" => "SSA", ".vtt" => "WebVTT", _ => null };
            var subName = Path.GetFileNameWithoutExtension(file);
            if (format is null || !(subName.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                subName.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase))) continue;
            var parts = subName[name.Length..].Split('.', StringSplitOptions.RemoveEmptyEntries);
            yield return new MediaStream
            {
                Type = StreamType.Subtitle, Format = format, ExternalPath = file,
                Language = parts.Select(Languages.Normalize).FirstOrDefault(l => l != "") ?? "",
                Forced = parts.Contains("forced", StringComparer.OrdinalIgnoreCase),
            };
        }
    }

    private static string Get(Dictionary<string, string> t, string key) => t.GetValueOrDefault(key, "");

    private static double Number(Dictionary<string, string> t, string key) =>
        double.TryParse(Get(t, key).Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
}

public static class Languages
{
    private static readonly Dictionary<string, string> Codes = Build();

    private static Dictionary<string, string> Build()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
        {
            var three = c.ThreeLetterISOLanguageName;
            if (three.Length != 3 || three == "ivl") continue;
            map.TryAdd(c.TwoLetterISOLanguageName, three);
            map.TryAdd(three, three);
            map.TryAdd(c.EnglishName, three);
        }
        // ISO 639-2/B karşılıkları ve dosya adlarında sık geçen yazımlar
        foreach (var (k, v) in new[] { ("ger", "deu"), ("fre", "fra"), ("chi", "zho"), ("cze", "ces"), ("dut", "nld"),
            ("gre", "ell"), ("per", "fas"), ("rum", "ron"), ("slo", "slk"), ("türkçe", "tur"), ("turkce", "tur") })
            map[k] = v;
        return map;
    }

    /// <summary>"tr", "tr-TR", "tur", "Turkish" → "tur". Bilinmeyen → boş.</summary>
    public static string Normalize(string value)
    {
        value = value.Trim();
        return Codes.TryGetValue(value, out var code) || Codes.TryGetValue(value.Split('-')[0], out code) ? code : "";
    }
}
