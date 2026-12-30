using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <summary>Onaya sunulan çevrimiçi eşleşme. Score 0-100.</summary>
public sealed record MetadataMatch(string Source, int Score, IReadOnlyDictionary<string, string> Tags)
{
    public override string ToString() => $"%{Score}  {string.Join(" · ",
        new[] { "artist", "title", "album", "date" }.Select(k => Tags.GetValueOrDefault(k, "")).Where(v => v != ""))}  ({Source})";
}

public sealed partial class OnlineMetadata(HttpClient http, Settings settings)
{
    private static readonly SemaphoreSlim MusicBrainzGate = new(1, 1);
    private static DateTime _lastMusicBrainz;

    public static HttpClient CreateHttpClient(Settings settings)
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(settings.UserAgent);
        return client;
    }

    public async Task<List<MetadataMatch>> SearchMusicBrainzAsync(string title, string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return [];
        var query = $"recording:\"{Clean(title)}\"" + (string.IsNullOrWhiteSpace(artist) ? "" : $" AND artist:\"{Clean(artist)}\"");
        var url = $"https://musicbrainz.org/ws/2/recording?fmt=json&limit=10&query={Uri.EscapeDataString(query)}";
        await MusicBrainzGate.WaitAsync(ct);
        try
        {
            // Hizmet saniyede en fazla bir istek kabul eder.
            var wait = _lastMusicBrainz.AddSeconds(1.1) - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            using var doc = await GetAsync(url, ct);
            return ParseMusicBrainz(doc.RootElement);
        }
        finally { _lastMusicBrainz = DateTime.UtcNow; MusicBrainzGate.Release(); }

        static string Clean(string s) => s.Replace("\\", " ").Replace("\"", " ").Trim();
    }

    public static List<MetadataMatch> ParseMusicBrainz(JsonElement root) => Items(root, "recordings").Select(r =>
    {
        var release = Items(r, "releases").FirstOrDefault();
        var tags = Tags(("title", Text(r, "title")), ("artist", Artists(r, "artist-credit")),
            ("album", Text(release, "title")), ("date", Text(r, "first-release-date")));
        return new MetadataMatch("MusicBrainz", (int)Number(r, "score"), tags);
    }).ToList();

    public async Task<List<MetadataMatch>> SearchAcoustIdAsync(MediaFile file, CancellationToken ct = default)
    {
        if (settings.AcoustIdKey == "") throw new InvalidOperationException(T("AcoustID için Ayarlar'dan API anahtarı girin."));
        using var body = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client"] = settings.AcoustIdKey,
            ["duration"] = ((int)file.Duration.TotalSeconds).ToString(CultureInfo.InvariantCulture),
            ["fingerprint"] = await FingerprintAsync(file.Path, ct),
            ["meta"] = "recordings releasegroups compress",
        });
        using var response = await http.PostAsync("https://api.acoustid.org/v2/lookup", body, ct);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (Text(doc.RootElement, "status") != "ok")
            throw new HttpRequestException("AcoustID: " + (doc.RootElement.TryGetProperty("error", out var e) ? Text(e, "message") : response.StatusCode.ToString()));
        return ParseAcoustId(doc.RootElement);
    }

    public static async Task<string> FingerprintAsync(string path, CancellationToken ct = default)
    {
        var (output, log, code) = await Ffmpeg.CaptureAsync(["-loglevel", "error", "-t", "120", "-i", path,
            "-map", "0:a:0", "-ac", "2", "-f", "chromaprint", "-fp_format", "base64", "-"], ct);
        return code == 0 ? Encoding.ASCII.GetString(output).Trim() : throw new FfmpegException(log);
    }

    public static List<MetadataMatch> ParseAcoustId(JsonElement root) =>
        (from result in Items(root, "results")
         from r in Items(result, "recordings")
         where Text(r, "title") != ""
         select new MetadataMatch("AcoustID", (int)Math.Round(Number(result, "score") * 100), Tags(
             ("title", Text(r, "title")), ("artist", Artists(r, "artists")),
             ("album", Text(Items(r, "releasegroups").FirstOrDefault(), "title"))))).Take(10).ToList();

    public async Task<List<MetadataMatch>> SearchTmdbAsync(string fileName, CancellationToken ct = default)
    {
        if (settings.TmdbKey == "") throw new InvalidOperationException(T("TMDB için Ayarlar'dan API anahtarı girin."));
        var (title, year) = ParseVideoName(fileName);
        using var doc = await GetAsync($"https://api.themoviedb.org/3/search/multi?language={CultureInfo.CreateSpecificCulture(Loc.Language).Name}" +
            $"&api_key={Uri.EscapeDataString(settings.TmdbKey)}&query={Uri.EscapeDataString(title)}", ct);
        return ParseTmdb(doc.RootElement, title, year);
    }

    public static List<MetadataMatch> ParseTmdb(JsonElement root, string title, string year) => Items(root, "results")
        .Where(r => Text(r, "media_type") is "movie" or "tv")
        .Select(r =>
        {
            string name = Text(r, "title") is { Length: > 0 } t ? t : Text(r, "name");
            string original = Text(r, "original_title") is { Length: > 0 } o ? o : Text(r, "original_name");
            string date = Text(r, "release_date") is { Length: > 0 } d ? d : Text(r, "first_air_date");
            bool sameName = new[] { name, original }.Contains(title, StringComparer.CurrentCultureIgnoreCase);
            int score = (sameName ? 60 : 30) + (year != "" && date.StartsWith(year) ? 40 : year == "" ? 20 : 0);
            return new MetadataMatch("TMDB", score, Tags(("title", name), ("date", date), ("comment", Text(r, "overview"))));
        }).OrderByDescending(m => m.Score).Take(10).ToList();

    [GeneratedRegex(@"[\s._(\[-]+(19\d\d|20\d\d)(?=$|[\s._)\]-])|[\s._(\[-]+(S\d{1,2}E\d|\d{3,4}p|BluRay|WEB|DVDRip|x26[45]|HDTV)", RegexOptions.IgnoreCase)]
    private static partial Regex NameEnd();

    /// <summary>"The.Movie.2015.1080p.x264.mkv" → ("The Movie", "2015").</summary>
    public static (string Title, string Year) ParseVideoName(string fileName)
    {
        var name = Regex.Replace(Path.GetFileNameWithoutExtension(fileName), @"^\[[^\]]*\]\s*", "");
        var end = NameEnd().Match(name);
        var title = end.Success && end.Index > 0 ? name[..end.Index] : name;
        return (Regex.Replace(title, @"[\s._]+", " ").Trim(), end.Success ? end.Groups[1].Value : "");
    }

    private async Task<JsonDocument> GetAsync(string url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, ct);
        // Adres API anahtarı içerebileceği için hata metnine yazılmaz.
        if (!response.IsSuccessStatusCode) 
            throw new HttpRequestException((int)response.StatusCode is 429 or 503
                ? T("Hizmet şu an yoğun, biraz sonra yeniden deneyin.") : F($"Hizmet {(int)response.StatusCode} hatası döndürdü."));
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private static Dictionary<string, string> Tags(params (string Key, string Value)[] items) =>
        items.Where(i => i.Value != "").ToDictionary(i => i.Key, i => i.Value);

    private static string Artists(JsonElement e, string key) => string.Join(", ", Items(e, key).Select(a => Text(a, "name")));
    private static IEnumerable<JsonElement> Items(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().ToList() : [];
    private static string Text(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static double Number(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
}
