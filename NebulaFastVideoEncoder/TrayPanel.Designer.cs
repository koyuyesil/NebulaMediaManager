using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NebulaFastVideoEncoder;

// Yalnızca görünüm. Davranış TrayPanel.cs içindedir.
partial class TrayPanel
{
    private const int PanelWidth = 300;

    private Grid _root = null!;
    private StackPanel _panel = null!;
    private TextBlock _status = null!;
    private ProgressBar _progress = null!;
    private Button _show = null!, _addFiles = null!, _start = null!, _cancel = null!, _settings = null!, _exit = null!;
    private ThemeSwitch _theme = null!;

    private void InitializeComponent()
    {
        Title = T("Nebula tepsi menüsü");
        SystemBackdrop = new DesktopAcrylicBackdrop();

        _status = Ui.Secondary();
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _progress = new ProgressBar { Maximum = 1, Margin = new Thickness(8, 0, 8, 4) };
        _show = MenuItem(T("Pencereyi göster"), "\uE8A7");
        _addFiles = MenuItem(T("Dosya ekle"), "\uE710");
        _start = MenuItem(T("İşle"), "\uE768");
        _cancel = MenuItem(T("İptal"), "\uE711");
        _settings = BottomButton(T("Ayarlar"), "\uE713");
        _exit = BottomButton(T("Çıkış"), "\uE7E8");
        _theme = new ThemeSwitch(labels: true);

        var header = Ui.Column(2, Ui.Text(BuildInfo.Product, "BodyStrong"), _status);
        header.Margin = new Thickness(8, 4, 8, 4);
        var bottom = Ui.Row(_settings, _exit);
        bottom.HorizontalAlignment = HorizontalAlignment.Right;

        _panel = Ui.Column(8, header, _progress, Group(_show, _addFiles, _start, _cancel), _theme, bottom);
        _panel.Width = PanelWidth;
        _panel.Padding = new Thickness(8);
        _root = new Grid { Children = { _panel } };
        Content = _root;
    }

    /// <summary>Birbiriyle ilgili satırlar aynı kartta durur; ayırıcı çizgi kullanılmaz.</summary>
    private static Border Group(params UIElement[] items) => Ui.Card(Ui.Column(0, items), 4);

    /// <summary>Solda kutulu simge, yanında metin.</summary>
    private static Button MenuItem(string text, string glyph)
    {
        var box = new Border
        {
            Width = 28, Height = 28, Child = Ui.Icon(glyph, 14),
            Style = Ui.Themed("Border", "BorderBrush=@CardStrokeColorDefaultBrush", "BorderThickness=1", "CornerRadius=6"),
        };
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        var content = Ui.Row(box, label);
        content.Spacing = 12;
        var button = new Button
        {
            Content = content, Height = 40, Padding = new Thickness(6, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Style = Ui.Themed("Button", "Background=Transparent", "BorderThickness=0", "CornerRadius=6"),
        };
        AutomationProperties.SetName(button, text);
        return button;
    }

    private static Button BottomButton(string text, string glyph) =>
        Ui.Labeled(new Button { Content = Ui.Icon(glyph, 14), Width = 32, Height = 32, Padding = new Thickness(0), CornerRadius = new CornerRadius(6) }, text);
}
