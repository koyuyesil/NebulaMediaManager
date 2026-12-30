using System.IO.Hashing;
using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <param name="Template">Etiketi olan dosyaların düzeni.</param>
/// <param name="Fallback">Düzenin istediği etiketler dosyada yoksa kullanılır.</param>
public sealed record NameFormat(string Template = OutputName.Default, string Fallback = OutputName.Default);

/// <summary>"{sanatçı}\{albüm}\{no} - {başlık}" gibi kalıplardan çıktı dosyasının adını üretir.</summary>
public static partial class OutputName
{
    public const string Default = "{ad}";

    /// <summary>Açıklamalar arayüzde T() ile çevrilir.</summary>
    public static readonly (string Token, string Meaning)[] Tokens =
    [
        ("{başlık}", "Başlık etiketi"), ("{sanatçı}", "Sanatçı etiketi"), ("{albüm}", "Albüm etiketi"),
        ("{no}", "Parça numarası etiketi"), ("{yıl}", "Tarih etiketindeki yıl"), ("{tür}", "Tür etiketi"),
        ("{ad}", "Mevcut dosya adı"), ("{sıra}", "İşlem sırası: 01, 02, 03"), ("{crc}", "Çıktı dosyasının CRC32 değeri"),
        ("{çözünürlük}", "Örneğin 1080p"), ("{video}", "Video biçimi, örneğin H.264"), ("{ses}", "Ses biçimi, örneğin AAC"),
        ("{fps}", "Kare hızı"), ("{bit}", "Renk derinliği, örneğin 10bit"), ("{kanal}", "Ses kanalı, örneğin 5.1"),
        ("{format}", "Dosya türü, örneğin MP4"), ("{bugün}", "Bugünün tarihi"),
    ];

    private static readonly string[] TagTokens = ["{başlık}", "{sanatçı}", "{albüm}", "{no}", "{yıl}", "{tür}"];

    /// <summary>Alanların arayüz İngilizce ya da başka bir dildeyken gösterilen adları.</summary>
    private static readonly Dictionary<string, string> English = new()
    {
        ["{başlık}"] = "{title}", ["{sanatçı}"] = "{artist}", ["{albüm}"] = "{album}", ["{no}"] = "{track}", ["{yıl}"] = "{year}", ["{tür}"] = "{genre}",
        ["{ad}"] = "{filename}", ["{sıra}"] = "{counter}", ["{çözünürlük}"] = "{res}", ["{ses}"] = "{audio}", ["{kanal}"] = "{channels}", ["{bugün}"] = "{today}",
    };

    /// <summary>Kalıbı arayüz dilindeki alan adlarıyla yazar. Ayarlarda her zaman Türkçe adlar saklanır.</summary>
    public static string Localize(string template) => Loc.Language == "tr" ? template
        : Token().Replace(template, m => English.GetValueOrDefault(m.Value, m.Value));

    /// <summary>Localize'ın tersi. %title% gibi mp3tag yazımına dokunmaz.</summary>
    public static string Normalize(string template) => Token().Replace(template, m => m.Value[0] == '{' ? Canonical(m.Value) : m.Value);

    /// <summary>mp3tag yazımı ve kısa İngilizce adlar.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["title"] = "{başlık}", ["artist"] = "{sanatçı}", ["album"] = "{albüm}", ["track"] = "{no}", ["year"] = "{yıl}", ["genre"] = "{tür}",
        ["filename"] = "{ad}", ["_filename"] = "{ad}", ["counter"] = "{sıra}", ["crc32"] = "{crc}",
        ["res"] = "{çözünürlük}", ["vcodec"] = "{video}", ["acodec"] = "{ses}", ["audio"] = "{ses}", ["today"] = "{bugün}", ["channels"] = "{kanal}", ["ext"] = "{format}",
    };

    [GeneratedRegex(@"\{[^{}]*\}|%\w+%")] private static partial Regex Token();
    [GeneratedRegex(@"\(\s*\)|\[\s*\]")] private static partial Regex EmptyBrackets();
    [GeneratedRegex(@"(\s+[-–·_]+)(?=\s+[-–·_]+(\s|$))")] private static partial Regex RepeatedSeparators();
    [GeneratedRegex(@"\s{2,}")] private static partial Regex Spaces();
    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)] private static partial Regex Reserved();

    /// <summary>"{Title}" veya "%title%" → "{başlık}". Tanınmayan yazım olduğu gibi kalır.</summary>
    private static string Canonical(string token)
    {
        if (Aliases.TryGetValue(token.Trim('{', '}', '%'), out var known)) return known;
        var braces = "{" + token.Trim('{', '}', '%') + "}";
        return Tokens.FirstOrDefault(t => t.Token.Equals(braces, StringComparison.OrdinalIgnoreCase)).Token ?? token;
    }

    /// <returns>Kalıptaki sorun veya null.</returns>
    public static string? Validate(string template)
    {
        if (string.IsNullOrWhiteSpace(template)) return T("Dosya adı boş olamaz.");
        foreach (Match m in Token().Matches(template))
            if (m.Value[0] == '{' && !Tokens.Any(t => t.Token == Canonical(m.Value))) return F($"{m.Value} tanınmıyor.");
        var rest = Token().Replace(template, "");
        if (rest.IndexOfAny(['{', '}']) >= 0) return T("Süslü parantezlerden biri eksik.");
        if (rest.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0) return T("Dosya adında : * ? \" < > | kullanılamaz.");
        // CRC ancak dosya yazıldıktan sonra belli olur; klasör ise öncesinde gerekir.
        return template.Split('\\', '/')[..^1].Any(UsesCrc) ? T("CRC alanı klasör adında kullanılamaz.") : null;
    }

    public static bool UsesCrc(string template) => Used(template).Contains("{crc}");
    public static bool UsesTags(string template) => Used(template).Intersect(TagTokens).Any();
    private static IEnumerable<string> Used(string template) => Token().Matches(template).Select(m => Canonical(m.Value));

    /// <summary>Başlık isteniyor ama yoksa ya da istenen etiketlerin hiçbiri yoksa yedek düzen seçilir.</summary>
    public static string Choose(Job job, NameFormat format)
    {
        var tags = Used(format.Template).Intersect(TagTokens).ToList();
        bool missing = tags.Count > 0 && (tags.All(t => TagValue(job, t) == "") || tags.Contains("{başlık}") && TagValue(job, "{başlık}") == "");
        return missing ? format.Fallback : format.Template;
    }

    /// <summary>Uzantısız göreli yol. \ veya / alt klasör açar; etiketlerin içindeki bölü işaretleri açmaz.</summary>
    /// <param name="inPlace">Dosya dönüştürülmeyecek; biçim bilgileri kaynaktan alınır.</param>
    public static string Build(Job job, NameFormat format, int number = 1, int total = 1, string crc = "", bool inPlace = false)
    {
        var name = Path.GetFileNameWithoutExtension(job.File.Path);
        var plans = inPlace ? null : FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(job.File));
        string Value(string token) => token switch
        {
            "{ad}" => name,
            "{sıra}" => number.ToString(new string('0', Math.Max(2, total.ToString().Length))),
            "{crc}" => crc,
            "{format}" => (inPlace ? Path.GetExtension(job.File.Path) : ContainerRules.Extension(job.Target)).TrimStart('.').ToUpperInvariant(),
            "{bugün}" => DateTime.Now.ToString("yyyy-MM-dd"),
            _ when TagTokens.Contains(token) => TagValue(job, token),
            _ => Technical(job, plans, token),
        };
        var parts = Choose(job, format).Split('\\', '/')
            .Select(part => Tidy(Token().Replace(part, m => Canonical(m.Value) is ['{', ..] token ? Clean(Value(token)) : m.Value))).ToList();
        if (parts[^1] == "") parts[^1] = name;
        return Path.Combine([.. parts.Where(p => p != "")]);
    }

    private static string TagValue(Job job, string token)
    {
        string Tag(string key) => (job.KeepTags ? job.Tags.GetValueOrDefault(key, "") : job.File.Tags.GetValueOrDefault(key, "")).Trim();
        return token switch
        {
            "{başlık}" => Tag("title"),
            "{sanatçı}" => Tag("artist"),
            "{albüm}" => Tag("album"),
            "{no}" => int.TryParse(Tag("track").Split('/')[0], out var no) ? no.ToString("00") : "",
            "{yıl}" => Tag("date") is { Length: >= 4 } date ? date[..4] : "",
            _ => Tag("genre"),
        };
    }

    /// <summary>Çıktıda ne olacaksa o yazılır: kodlanan akışta hedef biçim, kopyalananda kaynak biçim.</summary>
    private static string Technical(Job job, List<(StreamChoice Choice, StreamPlan Plan)>? plans, string token)
    {
        var type = token is "{ses}" or "{kanal}" ? StreamType.Audio : StreamType.Video;
        var plan = plans?.FirstOrDefault(p => p.Choice.Source.Type == type);
        if ((plans is null ? job.File.Of(type).FirstOrDefault() : plan?.Choice?.Source) is not { } s) return "";
        var codec = plan?.Plan?.Codec ?? "copy";
        switch (token)
        {
            case "{video}" or "{ses}":
                return codec switch
                {
                    "copy" => s.Format switch { "AVC" => "H.264", "HEVC" => "H.265", var f => f },
                    _ when Formats.CodecOf(codec) is { } v => v switch { VideoCodec.H264 => "H.264", VideoCodec.H265 => "H.265", _ => Formats.FormatName(v) },
                    "aac" => "AAC", "libmp3lame" => "MP3", "libopus" => "Opus", "ac3" => "AC-3", "flac" => "FLAC", _ => codec,
                };
            case "{çözünürlük}":
                return $"{(codec == "copy" ? s.Height : FfmpegCommandBuilder.OutputSize(s, job, codec).Height)}p";
            case "{fps}":
                return s.Fps > 0 ? s.Fps.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "fps" : "";
            case "{bit}":
                int depth = Formats.CodecOf(codec) is VideoCodec.H264 or VideoCodec.Vp9 ? 8 : s.BitDepth;
                return depth > 0 ? $"{depth}bit" : "";
            default: // {kanal}
                int channels = codec == "copy" ? s.Channels : FfmpegCommandBuilder.OutputChannels(s, job, codec);
                return channels switch { 0 => "", 1 => "1.0", 2 => "2.0", 6 => "5.1", 8 => "7.1", _ => $"{channels}ch" };
        }
    }

    /// <summary>Dosyanın CRC32 değeri; anime dosya adlarındaki [A1B2C3D4] ile aynı hesap.</summary>
    public static async Task<string> Crc32Async(string path, CancellationToken ct = default)
    {
        var crc = new Crc32();
        await using var stream = File.OpenRead(path);
        await crc.AppendAsync(stream, ct);
        return crc.GetCurrentHashAsUInt32().ToString("X8");
    }

    private static string Clean(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, c == ':' ? '-' : '_');
        return value;
    }

    /// <summary>Boş kalan alanların ardında "()", " - - " gibi artıklar bırakmaz.</summary>
    private static string Tidy(string part)
    {
        part = EmptyBrackets().Replace(part, "");
        part = Spaces().Replace(RepeatedSeparators().Replace(part, ""), " ");
        if (part.StartsWith(" - ") || part.StartsWith("- ")) part = part.TrimStart(' ', '-');
        if (part.EndsWith(" -") || part.EndsWith(" - ")) part = part.TrimEnd(' ', '-');
        // Windows sondaki noktayı ve boşluğu siler; ".." üst klasöre çıkar.
        part = part.Trim().TrimEnd('.', ' ');
        if (part.Length > 120) part = part[..120].TrimEnd('.', ' ');
        return Reserved().IsMatch(part) ? "_" + part : part;
    }
}
