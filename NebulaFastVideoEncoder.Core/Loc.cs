using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NebulaFastVideoEncoder.Core;

/// <summary>
/// Arayüz dili. Kodda Türkçe metin yazılır; çevirisi lang\en.json gibi dosyalarda Türkçesinin karşısında durur.
/// Yeni dil eklemek için klasöre yeni bir JSON dosyası koymak yeterlidir. Çevirisi olmayan metin Türkçe kalır.
/// </summary>
public static partial class Loc
{
    private const string Source = "tr";
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "lang");
    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentUICulture;
    private static Dictionary<string, string> _texts = [];

    /// <summary>Kullanılan dilin iki harfli kodu.</summary>
    public static string Language { get; private set; } = Source;

    public static IReadOnlyList<string> Available { get; } =
        [Source, .. Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToArray() : []];

    /// <param name="language">Boşsa Windows'un dili; o yoksa İngilizce.</param>
    public static void Use(string language)
    {
        if (!Available.Contains(language)) language = SystemCulture.TwoLetterISOLanguageName;
        if (!Available.Contains(language)) language = Available.Contains("en") ? "en" : Source;
        _texts = language == Source ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Folder, language + ".json"))) ?? [];
        Language = language;
        // Dil adları (Türkçe, Japonca…) .NET'ten gelir ve bu ayarı izler.
        var culture = SystemCulture.TwoLetterISOLanguageName == language ? SystemCulture : CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    /// <summary>Metnin seçili dildeki karşılığı.</summary>
    public static string T(string text) => _texts.GetValueOrDefault(text, text);

    /// <summary>
    /// Değişkenli metin: F($"{count} dosya hazır"). Sözlükteki anahtarı "{0} dosya hazır" olur.
    /// Çeviride "{0} file[|s]" yazılırsa ilk sayı 1 iken soldaki, değilse sağdaki ek kullanılır.
    /// </summary>
    public static string F(FormattableString text)
    {
        var format = T(text.Format);
        if (_texts.Count > 0) format = Plural().Replace(format, m => m.Groups[text.GetArgument(0) is 1 ? 1 : 2].Value);
        return string.Format(CultureInfo.CurrentCulture, format, text.GetArguments());
    }

    [GeneratedRegex(@"\[([^\[\]|]*)\|([^\[\]|]*)\]")] private static partial Regex Plural();
}
