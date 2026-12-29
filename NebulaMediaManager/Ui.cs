using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using NebulaMediaManager.Core;

namespace NebulaMediaManager;

internal enum Tone { Neutral, Success, Info, Caution, Critical }

/// <summary>Bütün ekranların kullandığı ortak görünüm parçaları.</summary>
internal static class Ui
{
    private static readonly Dictionary<string, Style> Styles = [];

    /// <summary>
    /// Tema kaynağına bağlı stil. Renkler koddan bir kez atanırsa açık/koyu geçişinde değişmez;
    /// ThemeResource yalnızca işaretleme içinde canlı kaldığı için stil küçük bir metinden yüklenir.
    /// </summary>
    public static Style Themed(string type, params string[] setters)
    {
        var key = type + "|" + string.Join('|', setters);
        if (Styles.TryGetValue(key, out var cached)) return cached;
        var body = string.Concat(setters.Select(s => s.Split('=')).Select(p =>
            $"<Setter Property='{p[0]}' Value='{(p[1].StartsWith('@') ? $"{{ThemeResource {p[1][1..]}}}" : p[1])}'/>"));
        return Styles[key] = (Style)XamlReader.Load(
            $"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='{type}'>{body}</Style>");
    }

    public static Style TextStyle(string name) => (Style)Application.Current.Resources[name + "TextBlockStyle"];

    public static TextBlock Text(string text, string style = "Body") =>
        new() { Text = text, Style = TextStyle(style), TextWrapping = TextWrapping.Wrap };

    public static TextBlock Secondary(string text = "") => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        Style = Themed("TextBlock", "Foreground=@TextFillColorSecondaryBrush", "FontSize=12", "LineHeight=16"),
    };

    public static FontIcon Icon(string glyph, double size = 16) => new() { Glyph = glyph, FontSize = size };

    public static Border Card(UIElement child, double padding = 16) => new()
    {
        Style = Themed("Border", "Background=@CardBackgroundFillColorDefaultBrush", "BorderBrush=@CardStrokeColorDefaultBrush",
            "BorderThickness=1", "CornerRadius=8"),
        Padding = new Thickness(padding),
        Child = child,
    };

    /// <summary>Renk tek başına anlam taşımaz; her zaman yazıyla birlikte kullanılır.</summary>
    public static Border Chip(string text, Tone tone)
    {
        var name = tone switch { Tone.Success => "Success", Tone.Info => "Attention", Tone.Caution => "Caution", Tone.Critical => "Critical", _ => "Neutral" };
        return new Border
        {
            Style = Themed("Border", $"Background=@SystemFillColor{name}BackgroundBrush", "CornerRadius=10"),
            Padding = new Thickness(8, 2, 8, 3),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock { Text = text, FontSize = 12, Style = Themed("TextBlock", $"Foreground=@SystemFillColor{name}Brush") },
        };
    }

    public static Tone ToneOf(CompatibilityStatus status) => status switch
    {
        CompatibilityStatus.Approved => Tone.Success,
        CompatibilityStatus.FixWithoutEncoding => Tone.Info,
        CompatibilityStatus.Partial => Tone.Caution,
        _ => Tone.Critical,
    };

    /// <summary>Dokunmaya uygun, ekran okuyucunun okuyabildiği simge düğmesi.</summary>
    public static T Labeled<T>(T element, string label) where T : FrameworkElement
    {
        AutomationProperties.SetName(element, label);
        ToolTipService.SetToolTip(element, label);
        return element;
    }

    /// <summary>Simgeli ve yazılı düğme. İçerik panel olduğu için ekran okuyucu adı ayrıca verilir.</summary>
    public static Button IconButton(string glyph, string text)
    {
        var button = new Button { Content = Row(Icon(glyph), new TextBlock { Text = text }), MinHeight = 40 };
        AutomationProperties.SetName(button, text);
        return button;
    }

    public static StackPanel Row(params UIElement[] children) => Stack(Orientation.Horizontal, 8, children);
    public static StackPanel Column(double spacing, params UIElement[] children) => Stack(Orientation.Vertical, spacing, children);

    private static StackPanel Stack(Orientation orientation, double spacing, UIElement[] children)
    {
        var panel = new StackPanel { Orientation = orientation, Spacing = spacing };
        foreach (var c in children) panel.Children.Add(c);
        return panel;
    }

    /// <summary>Sütun genişlikleri: 0 = içerik kadar, diğerleri oransal.</summary>
    public static Grid Columns(double spacing, params (UIElement Element, double Star)[] cells)
    {
        var grid = new Grid { ColumnSpacing = spacing };
        for (int i = 0; i < cells.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition
                { Width = cells[i].Star == 0 ? GridLength.Auto : new GridLength(cells[i].Star, GridUnitType.Star) });
            Grid.SetColumn((FrameworkElement)cells[i].Element, i);
            grid.Children.Add(cells[i].Element);
        }
        return grid;
    }
}

/// <summary>Akış ve dosya bilgilerinin okunur yazımı.</summary>
internal static class Describe
{
    public static string Language(string code) =>
        code == "" ? "Dil belirtilmemiş" : System.Globalization.CultureInfo.GetCultureInfo(code).DisplayName;

    public static string Format(MediaStream s) => s.Format switch { "AVC" => "H.264", "HEVC" => "H.265", "SubRip" => "SRT", "Timed Text" => "Metin", _ => s.Format };

    public static string Stream(MediaStream s) => s.Type switch
    {
        StreamType.Video => $"{Format(s)} {s.Profile} · {s.Width}×{s.Height} · {s.Fps:0.##} fps" + (s.BitDepth > 8 ? $" · {s.BitDepth}-bit" : "") + (s.Hdr ? " · HDR" : ""),
        StreamType.Audio => $"{Format(s)} · {s.Channels switch { 1 => "mono", 2 => "stereo", 6 => "5.1", 8 => "7.1", var n => $"{n} kanal" }}",
        _ => Format(s) + (s.ExternalPath is null ? "" : $" · {Path.GetFileName(s.ExternalPath)}"),
    };

    public static string File(MediaFile f)
    {
        var parts = new List<string>();
        if (f.Video is { } v) parts.Add($"{v.Height}p {Format(v)}");
        int audio = f.Of(StreamType.Audio).Count(), subtitles = f.Of(StreamType.Subtitle).Count();
        if (f.Video is null && f.Of(StreamType.Audio).FirstOrDefault() is { } a) parts.Add(Stream(a));
        else if (audio > 0) parts.Add($"{audio} ses");
        if (subtitles > 0) parts.Add($"{subtitles} altyazı");
        parts.Add(f.Duration.ToString(f.Duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss"));
        try { parts.Add(Size(new FileInfo(f.Path).Length)); } catch (IOException) { }
        return string.Join(" · ", parts);
    }

    private static string Size(long bytes) => bytes switch
        { >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB", >= 1 << 20 => $"{bytes / (double)(1 << 20):0} MB", _ => $"{bytes / 1024.0:0} KB" };

    public static string Remaining(TimeSpan t) => t.TotalMinutes < 1 ? "1 dakikadan az kaldı"
        : t.TotalHours < 1 ? $"yaklaşık {Math.Ceiling(t.TotalMinutes):0} dakika kaldı" : $"yaklaşık {(int)t.TotalHours} saat {t.Minutes} dakika kaldı";

    public static string Quality(int crf) => $"CRF {crf} · " + crf switch
        { <= 17 => "çok yüksek kalite, büyük dosya", <= 21 => "yüksek kalite (önerilen)", <= 24 => "iyi kalite, küçük dosya", _ => "düşük kalite, en küçük dosya" };

    public static string Container(Container c) => c switch
    {
        Core.Container.Mkv => "MKV", Core.Container.Mp4 => "MP4", Core.Container.WebM => "WebM",
        Core.Container.M4a => "AAC / M4A (yalnızca ses)", Core.Container.Mp3 => "MP3 (yalnızca ses)", _ => "Opus (yalnızca ses)",
    };

    public static string Codec(VideoCodec c) => c switch
        { VideoCodec.H264 => "H.264 (en uyumlu)", VideoCodec.H265 => "H.265 (daha küçük)", VideoCodec.Av1 => "AV1 (en küçük)", VideoCodec.Vp9 => "VP9", _ => "Uyuyorsa kopyala" };

    public static string Codec(AudioCodec c, Container container) => c switch
    {
        AudioCodec.Auto when container.IsAudio() => container switch { Core.Container.M4a => "AAC", Core.Container.Mp3 => "MP3", _ => "Opus" },
        AudioCodec.Auto => "Uyuyorsa kopyala", AudioCodec.Ac3 => "AC-3 (Dolby Digital)", AudioCodec.Flac => "FLAC (kayıpsız)", _ => Formats.FormatName(c),
    };

    /// <summary>Kart açıklaması: "MP4 · H.265 · 720p · AAC 128k"</summary>
    public static string Custom(CustomFormat f)
    {
        var parts = new List<string> { ContainerRules.Extension(f.Target)[1..].ToUpperInvariant() };
        if (!f.Target.IsAudio())
        {
            if (f.Video != VideoCodec.Auto) parts.Add(f.Video switch { VideoCodec.H264 => "H.264", VideoCodec.H265 => "H.265", _ => Formats.FormatName(f.Video) });
            if (f.MaxHeight > 0) parts.Add($"{f.MaxHeight}p");
        }
        var audio = $"{(f.Audio == AudioCodec.Auto ? "" : Formats.FormatName(f.Audio))} {(f.AudioKbps > 0 ? $"{f.AudioKbps}k" : "")}".Trim();
        if (audio != "") parts.Add(audio);
        return string.Join(" · ", parts);
    }

    public static (string Title, string Detail, string Glyph) Profile(Profile p) => p switch
    {
        Core.Profile.QuickFix => ("Hızlı düzelt", "MP4 yapar, videoyu yeniden kodlamaz", "\uE945"),
        Core.Profile.PlayAnywhere => ("Her yerde oynat", "MP4, yalnızca gerekiyorsa kodlar", "\uE7F4"),
        Core.Profile.Archive => ("Arşivle", "MKV, akışları aynen saklar", "\uE7B8"),
        Core.Profile.Web => ("Web için", "WebM, gerekirse VP9 ve Opus", "\uE774"),
        Core.Profile.AudioOnly => ("Yalnızca ses", "AAC, MP3 veya Opus dosyası", "\uE8D6"),
        _ => ("Etiketleri düzenle", "Ses verisine dokunmaz", "\uE8EC"),
    };
}
