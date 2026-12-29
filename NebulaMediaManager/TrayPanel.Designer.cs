using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NebulaMediaManager;

// Yalnızca görünüm. Davranış TrayPanel.cs içindedir.
partial class TrayPanel
{
    private const int PanelWidth = 300;

    private Grid _root = null!;
    private StackPanel _panel = null!;
    private TextBlock _status = null!;
    private ProgressBar _progress = null!;
    private Button _show = null!, _addFiles = null!, _start = null!, _cancel = null!, _settings = null!, _exit = null!;
    private RadioButton[] _themes = null!;

    private void InitializeComponent()
    {
        Title = "Nebula tepsi menüsü";
        SystemBackdrop = new DesktopAcrylicBackdrop();

        _status = new TextBlock { Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        _progress = new ProgressBar { Maximum = 1, Margin = new Thickness(8, 4, 8, 4) };
        _show = MenuButton("Pencereyi göster", Symbol.NewWindow);
        _addFiles = MenuButton("Dosya ekle", Symbol.OpenFile);
        _start = MenuButton("İşle", Symbol.Play);
        _cancel = MenuButton("İptal", Symbol.Cancel);
        _settings = MenuButton("Ayarlar", Symbol.Setting);
        _exit = MenuButton("Çıkış", Symbol.Cancel);

        // Sıra AppTheme ile aynıdır.
        _themes =
        [
            new RadioButton { Content = "Sistem", GroupName = "tema", MinWidth = 0 },
            new RadioButton { Content = "Açık", GroupName = "tema", MinWidth = 0 },
            new RadioButton { Content = "Koyu", GroupName = "tema", MinWidth = 0 },
        ];
        var themes = new Grid { Margin = new Thickness(12, 4, 0, 4) };
        for (int i = 0; i < _themes.Length; i++)
        {
            themes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_themes[i], i);
            themes.Children.Add(_themes[i]);
        }

        _panel = new StackPanel
        {
            Width = PanelWidth,
            Padding = new Thickness(8),
            Spacing = 2,
            Children =
            {
                new StackPanel
                {
                    Margin = new Thickness(12, 6, 12, 6),
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = "Nebula Media Manager", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                        _status,
                    },
                },
                _progress,
                new MenuFlyoutSeparator(),
                _show, _addFiles, _start, _cancel,
                new MenuFlyoutSeparator(),
                themes,
                new MenuFlyoutSeparator(),
                _settings, _exit,
            },
        };
        _root = new Grid { Children = { _panel } };
        Content = _root;
    }

    private static Button MenuButton(string text, Symbol symbol)
    {
        var button = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children = { new SymbolIcon(symbol), new TextBlock { Text = text } },
            },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            MinHeight = 40,
        };
        AutomationProperties.SetName(button, text);
        return button;
    }
}
