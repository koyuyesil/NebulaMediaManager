using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>
/// Sistem, Açık ve Koyu arasında kayan düğme. Bölüme dokunarak, başparmağı sürükleyerek veya ok tuşlarıyla değişir.
/// Ekran okuyucu onu üç seçenekli bir grup olarak görür.
/// </summary>
internal sealed partial class ThemeSwitch : Grid
{
    private static readonly string[] Glyphs = ["\uE770", "\uE706", "\uE708"]; // sıra AppTheme ile aynıdır
    private static readonly ControlTemplate Plain = (ControlTemplate)XamlReader.Load(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='RadioButton'><Grid Background='Transparent'>" +
        "<ContentPresenter Content='{TemplateBinding Content}' Foreground='{TemplateBinding Foreground}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");

    private const double Frame = 8; // iki yandaki kenarlık (1) ve boşluk (3)
    private readonly RadioButton[] _options;
    private readonly TranslateTransform _offset = new();
    private readonly Border _thumb;
    private AppTheme _value;
    private bool _loading;

    /// <summary>Kullanıcı seçimi değiştirdi.</summary>
    public event Action<AppTheme>? Selected;

    /// <param name="labels">Simgenin yanında yazı da göster.</param>
    public ThemeSwitch(bool labels)
    {
        // Yalnız simgeli düğmede başparmak 24x24 piksellik tam bir daire olur; daha geniş olsaydı elips görünürdü.
        Height = labels ? 40 : 32;
        if (!labels) Width = 3 * (Height - Frame) + Frame;
        // Tepsi menüsünde (yazılı hali) köşeler kart ve satırlarla aynıdır; pencerede tam yuvarlaktır.
        var round = new CornerRadius(labels ? 6 : (Height - Frame) / 2);
        Padding = new Thickness(3);
        VerticalAlignment = VerticalAlignment.Center;
        Style = labels ? TrayLook.Themed("Grid", "Background=@TrayCard", "BorderBrush=@TrayBorder", "BorderThickness=1")
            : Ui.Themed("Grid", "Background=@ControlFillColorSecondaryBrush", "BorderBrush=@ControlStrokeColorDefaultBrush", "BorderThickness=1");
        CornerRadius = new CornerRadius(labels ? 7 : Height / 2);
        _thumb = new Border { Style = Ui.Themed("Border", "Background=@AccentFillColorDefaultBrush"), CornerRadius = round, RenderTransform = _offset };
        Children.Add(_thumb);

        string[] names = [T("Sistem"), T("Açık"), T("Koyu")];
        var group = Guid.NewGuid().ToString(); // ana pencere ve tepsi birbirinin seçimini bozmasın
        _options = names.Select((name, i) =>
        {
            var icon = Ui.Icon(Glyphs[i], 14);
            var content = Ui.Row(icon);
            content.Spacing = 6;
            if (labels) content.Children.Add(new TextBlock { Text = name, FontSize = 12 });
            var option = new RadioButton
            {
                Template = Plain, Content = content, GroupName = group, MinWidth = 0, MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                ManipulationMode = ManipulationModes.TranslateX, CornerRadius = round,
            };
            Ui.Labeled(option, F($"Tema: {name}"));
            option.Checked += (_, _) => Choose((AppTheme)i);
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SetColumn(option, i);
            Children.Add(option);
            return option;
        }).ToArray();

        SizeChanged += (_, _) => _offset.X = Position(_value);
        ManipulationDelta += (_, e) => _offset.X = Math.Clamp(_offset.X + e.Delta.Translation.X, 0, Position(AppTheme.Dark));
        ManipulationCompleted += (_, _) =>
        {
            var nearest = (AppTheme)(int)Math.Round(_offset.X / Math.Max(1, Position(AppTheme.Light)));
            if (nearest == _value) Slide(); else _options[(int)nearest].IsChecked = true;
        };
        Show(AppTheme.System);
    }

    /// <summary>Selected olayını tetiklemeden gösterir.</summary>
    public void Show(AppTheme theme)
    {
        _loading = true;
        _options[(int)theme].IsChecked = true;
        Choose(theme);
        _loading = false;
    }

    private void Choose(AppTheme theme)
    {
        bool changed = _value != theme;
        _value = theme;
        // Başparmağın üstündeki yazı vurgu rengine göre okunur kalır.
        for (int i = 0; i < _options.Length; i++)
            _options[i].Style = Ui.Themed("RadioButton", i == (int)theme ? "Foreground=@TextOnAccentFillColorPrimaryBrush" : "Foreground=@TextFillColorPrimaryBrush");
        Slide();
        if (changed && !_loading) Selected?.Invoke(theme);
    }

    private double Position(AppTheme theme) => _thumb.ActualWidth * (int)theme;

    private void Slide()
    {
        double from = _offset.X, to = Position(_value);
        if (from == to) return;
        if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) { _offset.X = to; return; }
        // Animasyon bitince değer yerel olarak yazılır; yoksa sürüklemede konum değiştirilemez.
        var move = new DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(180), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(move, _offset);
        Storyboard.SetTargetProperty(move, "X");
        var story = new Storyboard { Children = { move } };
        story.Completed += (_, _) => { story.Stop(); _offset.X = Position(_value); };
        story.Begin();
    }
}
