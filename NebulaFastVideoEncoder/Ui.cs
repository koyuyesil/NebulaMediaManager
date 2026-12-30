using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using NebulaFastVideoEncoder.Core;
using Windows.UI;

namespace NebulaFastVideoEncoder;

/// <summary>Renkli kutucukların renkleri; vurgu rengi Windows'tan gelir. Hepsi üzerinde beyaz simge veya yazı okunacak koyuluktadır, bu yüzden iki temada da aynıdır.</summary>
internal static class Palette
{
    public static readonly Color Violet = Rgb(0x6D4AE0), Blue = Rgb(0x1F6FD6), Teal = Rgb(0x0B7A75), Orange = Rgb(0xB85A0C), Pink = Rgb(0xC2347A), Slate = Rgb(0x5B6478);

    private static Color Rgb(int value) => Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
}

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

    /// <summary>Pencerenin altındaki 28 piksellik durum çubuğu: solda durum, ortada ilerleme, sağda uygulama bilgisi.</summary>
    public static Border StatusBar(TextBlock status, UIElement progress, TextBlock info)
    {
        foreach (var text in new[] { status, info })
        {
            text.TextWrapping = TextWrapping.NoWrap;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.VerticalAlignment = VerticalAlignment.Center;
        }
        return new Border
        {
            Height = 28, Padding = new Thickness(16, 0, 16, 0),
            Style = Themed("Border", "Background=@LayerFillColorDefaultBrush", "BorderBrush=@CardStrokeColorDefaultBrush", "BorderThickness=0,1,0,0"),
            Child = Columns(16, (status, 1), (progress, 0), (info, 0)),
        };
    }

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

    /// <summary>Renkli zeminde beyaz simge.</summary>
    public static Border Tile(string glyph, Color color, double size = 32) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(color), HorizontalAlignment = HorizontalAlignment.Left,
        Child = new FontIcon { Glyph = glyph, FontSize = size / 2, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) },
    };

    /// <summary>Dosyanın neyle uyumlu olduğunu gösteren etiketler: DXVA ve Web.</summary>
    public static IEnumerable<Border> Badges(Compatibility c)
    {
        if (c.Dxva) yield return Badge("DXVA", Palette.Violet, T("Ekran kartı videoyu donanımla çözer (DXVA): H.264, 8-bit, level 4.1 sınırları içinde"));
        if (c.Web) yield return Badge("Web", Palette.Teal, T("Güncel tarayıcılarda doğrudan oynar"));
    }

    private static Border Badge(string text, Color color, string meaning) => Labeled(new Border
    {
        Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2),
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) },
    }, $"{text}: {meaning}");

    public static Tone ToneOf(CompatibilityStatus status) => status switch
    {
        CompatibilityStatus.Universal => Tone.Success,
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
        code == "" ? T("Dil belirtilmemiş") : System.Globalization.CultureInfo.GetCultureInfo(code).DisplayName;

    public static string Format(MediaStream s) => s.Format switch { "AVC" => "H.264", "HEVC" => "H.265", "SubRip" => "SRT", "Timed Text" => T("Metin"), _ => s.Format };

    private static string Channels(int n) => n switch { 1 => "mono", 2 => "stereo", 6 => "5.1", 8 => "7.1", _ => F($"{n} kanal") };

    /// <summary>Türkçede %45, İngilizcede 45%.</summary>
    public static string Percent(double fraction) => fraction.ToString("P0", System.Globalization.CultureInfo.CurrentUICulture);

    public static string Stream(MediaStream s) => s.Type switch
    {
        StreamType.Video => $"{Format(s)} {s.Profile} · {s.Width}×{s.Height} · {s.Fps:0.##} fps" + (s.BitDepth > 8 ? $" · {s.BitDepth}-bit" : "") + (s.Hdr ? " · HDR" : ""),
        StreamType.Audio => $"{Format(s)} · {Channels(s.Channels)}",
        _ => Format(s) + (s.ExternalPath is null ? "" : $" · {Path.GetFileName(s.ExternalPath)}"),
    };

    public static string File(MediaFile f)
    {
        var parts = new List<string>();
        if (f.Video is { } v) parts.Add($"{v.Height}p {Format(v)}");
        int audio = f.Of(StreamType.Audio).Count(), subtitles = f.Of(StreamType.Subtitle).Count();
        if (f.Video is null && f.Of(StreamType.Audio).FirstOrDefault() is { } a) parts.Add(Stream(a));
        else if (audio > 0) parts.Add(F($"{audio} ses"));
        if (subtitles > 0) parts.Add(F($"{subtitles} altyazı"));
        parts.Add(f.Duration.ToString(f.Duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss"));
        try { parts.Add(Size(new FileInfo(f.Path).Length)); } catch (IOException) { }
        return string.Join(" · ", parts);
    }

    /// <summary>"NVIDIA NVENC · 199 fps (8,3×) · 12 sn"</summary>
    public static string Speed(SpeedEntry e) => $"{e.Method} · {e.FramesPerSecond:0} fps ({e.Speed:0.0}×) · " +
        (e.Seconds < 60 ? F($"{e.Seconds:0.0} sn") : TimeSpan.FromSeconds(e.Seconds).ToString(e.Seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss"));

    public static string Size(long bytes) => bytes switch
        { >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB", >= 1 << 20 => $"{bytes / (double)(1 << 20):0} MB", _ => $"{bytes / 1024.0:0} KB" };

    public static string Remaining(TimeSpan t) => t.TotalMinutes < 1 ? T("1 dakikadan az kaldı")
        : t.TotalHours < 1 ? F($"yaklaşık {Math.Ceiling(t.TotalMinutes):0} dakika kaldı") : F($"yaklaşık {(int)t.TotalHours} saat {t.Minutes} dakika kaldı");

    public static string Quality(int crf) => $"CRF {crf} · " + crf switch
        { <= 17 => T("çok yüksek kalite, büyük dosya"), <= 21 => T("yüksek kalite (önerilen)"), <= 24 => T("iyi kalite, küçük dosya"), _ => T("düşük kalite, en küçük dosya") };

    public static string Container(Container c) => c switch
    {
        Core.Container.Mkv => "MKV", Core.Container.Mp4 => "MP4", Core.Container.WebM => "WebM",
        Core.Container.M4a => T("AAC / M4A (yalnızca ses)"), Core.Container.Mp3 => T("MP3 (yalnızca ses)"), _ => T("Opus (yalnızca ses)"),
    };

    public static string CodecName(VideoCodec c) => c switch { VideoCodec.H264 => "H.264", VideoCodec.H265 => "H.265", _ => Formats.FormatName(c) };

    public static string Codec(VideoCodec c) => c switch
        { VideoCodec.H264 => T("H.264 (en uyumlu)"), VideoCodec.H265 => T("H.265 (daha küçük)"), VideoCodec.Av1 => T("AV1 (en küçük)"), VideoCodec.Vp9 => "VP9", _ => T("Uyuyorsa kopyala") };

    public static string Codec(AudioCodec c, Container container) => c switch
    {
        AudioCodec.Auto when container.IsAudio() => container switch { Core.Container.M4a => "AAC", Core.Container.Mp3 => "MP3", _ => "Opus" },
        AudioCodec.Auto => T("Uyuyorsa kopyala"), AudioCodec.Ac3 => "AC-3 (Dolby Digital)", AudioCodec.Flac => T("FLAC (kayıpsız)"), _ => Formats.FormatName(c),
    };

    /// <summary>Kart açıklaması: "MP4 · H.265 · 720p · AAC 128k"</summary>
    public static string Custom(CustomFormat f)
    {
        var parts = new List<string> { ContainerRules.Extension(f.Target)[1..].ToUpperInvariant() };
        if (!f.Target.IsAudio())
        {
            if (f.Video != VideoCodec.Auto) parts.Add(CodecName(f.Video));
            if (f.MaxHeight > 0) parts.Add($"{f.MaxHeight}p");
        }
        var audio = $"{(f.Audio == AudioCodec.Auto ? "" : Formats.FormatName(f.Audio))} {(f.AudioKbps > 0 ? $"{f.AudioKbps}k" : "")}".Trim();
        if (audio != "") parts.Add(audio);
        return string.Join(" · ", parts);
    }

    public static (string Title, string Detail, string Glyph, Color Color) Profile(Profile p) => p switch
    {
        Core.Profile.QuickFix => (T("Hızlı düzelt"), T("MP4 yapar, videoyu yeniden kodlamaz"), "\uE945", Palette.Orange),
        Core.Profile.PlayAnywhere => (T("Her yerde oynat"), T("MP4, yalnızca gerekiyorsa kodlar"), "\uE7F4", Palette.Blue),
        Core.Profile.Archive => (T("Arşivle"), T("MKV, akışları aynen saklar"), "\uE7B8", Palette.Violet),
        Core.Profile.Web => (T("Web için"), T("WebM, gerekirse VP9 ve Opus"), "\uE774", Palette.Teal),
        Core.Profile.AudioOnly => (T("Yalnızca ses"), T("AAC, MP3 veya Opus dosyası"), "\uE8D6", Palette.Pink),
        _ => (T("Etiketleri düzenle"), T("Ses verisine dokunmaz"), "\uE8EC", Palette.Slate),
    };
}
