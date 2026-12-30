using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace NebulaFastVideoEncoder;

/// <summary>
/// Tepsi menüsünün renkleri, ölçüleri ve satırları (docs/DESIGN.md). Örnek SnapDesk menüsüdür; aynı dosya
/// Nebula QR &amp; Clipboard uygulamasında da vardır, biri değişirse öbürü de değiştirilir.
/// </summary>
internal static class TrayLook
{
    public const double Width = 250;

    private const string Xmlns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
    private static bool _colorsAdded;

    private static readonly (string Key, string Light, string Dark, string Contrast)[] Colors =
    [
        ("TrayBackground", "#FBFBFC", "#1F2023", "{ThemeResource SystemColorWindowColor}"),
        ("TrayCard", "#0D000000", "#26FFFFFF", "{ThemeResource SystemColorWindowColor}"),
        ("TrayBorder", "#1F000000", "#30FFFFFF", "{ThemeResource SystemColorWindowTextColor}"),
        ("TrayText", "#1B1B1F", "#F2F2F2", "{ThemeResource SystemColorWindowTextColor}"),
        ("TraySecondary", "#A6000000", "#B3FFFFFF", "{ThemeResource SystemColorWindowTextColor}"),
        ("ButtonBackgroundPointerOver", "#14000000", "#24FFFFFF", "{ThemeResource SystemColorHighlightColor}"),
        ("ButtonBackgroundPressed", "#26000000", "#40FFFFFF", "{ThemeResource SystemColorHighlightColor}"),
        ("ButtonForegroundPointerOver", "#1B1B1F", "#F2F2F2", "{ThemeResource SystemColorHighlightTextColor}"),
        ("ButtonForegroundPressed", "#1B1B1F", "#F2F2F2", "{ThemeResource SystemColorHighlightTextColor}"),
        ("ButtonBorderBrushPointerOver", "#1F000000", "#30FFFFFF", "{ThemeResource SystemColorWindowTextColor}"),
        ("ButtonBorderBrushPressed", "#1F000000", "#30FFFFFF", "{ThemeResource SystemColorWindowTextColor}"),
    ];

    private static ResourceDictionary Dictionary(bool buttons)
    {
        string Theme(string name, Func<(string Key, string Light, string Dark, string Contrast), string> color) =>
            $"<ResourceDictionary x:Key='{name}'>" + string.Concat(Colors.Where(c => c.Key.StartsWith("Button") == buttons)
                .Select(c => $"<SolidColorBrush x:Key='{c.Key}' Color='{color(c)}'/>")) + "</ResourceDictionary>";
        return (ResourceDictionary)XamlReader.Load($"<ResourceDictionary {Xmlns}><ResourceDictionary.ThemeDictionaries>" +
            Theme("Light", c => c.Light) + Theme("Default", c => c.Dark) + Theme("HighContrast", c => c.Contrast) +
            "</ResourceDictionary.ThemeDictionaries></ResourceDictionary>");
    }

    /// <summary>Menü renklerini kullanan stil; renkler ilk kullanımda uygulamaya eklenir.</summary>
    public static Style Themed(string type, params string[] setters)
    {
        if (!_colorsAdded) Application.Current.Resources.MergedDictionaries.Add(Dictionary(buttons: false));
        _colorsAdded = true;
        return Ui.Themed(type, setters);
    }

    public static StackPanel Panel(params UIElement[] children)
    {
        var panel = new StackPanel { Width = Width, Padding = new Thickness(8), Style = Themed("StackPanel", "Background=@TrayBackground") };
        panel.Resources.MergedDictionaries.Add(Dictionary(buttons: true)); // fare ve basma renkleri yalnızca bu menüde değişir
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    /// <param name="below">Başlığın altındaki boşlukta durur, menünün boyunu değiştirmez.</param>
    public static Grid Header(string product, UIElement status, FrameworkElement? below = null)
    {
        var text = new StackPanel { Height = 35, Margin = new Thickness(8, 4, 8, 10) };
        text.Children.Add(new TextBlock { Text = product, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Style = Themed("TextBlock", "Foreground=@TrayText") });
        text.Children.Add(status);
        var header = new Grid { Children = { text } };
        if (below is not null)
        {
            below.VerticalAlignment = VerticalAlignment.Bottom;
            below.Margin = new Thickness(8, 0, 8, 3);
            header.Children.Add(below);
        }
        return header;
    }

    public static TextBlock Status() => new()
    {
        TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1, Style = Themed("TextBlock", "Foreground=@TraySecondary", "FontSize=12"),
    };

    public static Border Card(params UIElement[] rows)
    {
        var stack = new StackPanel();
        foreach (var row in rows) stack.Children.Add(row);
        return new Border
        {
            Child = stack, Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 7),
            Style = Themed("Border", "Background=@TrayCard", "BorderBrush=@TrayBorder", "BorderThickness=1", "CornerRadius=7"),
        };
    }

    /// <summary>Solda kutulu simge, yanında metin, kısayol tuşu ve seçili seçenekleri gösteren nokta.</summary>
    public static (Button Button, Ellipse Dot) Row(string glyph, string text, string key)
    {
        var grid = new Grid();
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        void Add(FrameworkElement element, int column)
        {
            element.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        Add(new Border { Width = 28, Height = 28, Child = Ui.Icon(glyph, 14), Style = Themed("Border", "BorderBrush=@TrayBorder", "BorderThickness=1", "CornerRadius=6") }, 0);
        Add(new TextBlock { Text = text, FontSize = 13.5, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 0, 0) }, 1);
        Add(new Border
        {
            MinWidth = 20, Height = 20, Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(8, 0, 0, 0),
            Style = Themed("Border", "BorderBrush=@TrayBorder", "BorderThickness=1", "CornerRadius=4"),
            Child = new TextBlock
            {
                Text = key, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Style = Themed("TextBlock", "Foreground=@TraySecondary", "FontSize=11"),
            },
        }, 2);
        var dot = new Ellipse { Width = 6, Height = 6, Margin = new Thickness(10, 0, 0, 0), Opacity = 0, Style = Themed("Ellipse", "Fill=@AccentFillColorDefaultBrush") };
        Add(dot, 3);
        var button = new Button
        {
            Content = grid, Height = 40, Padding = new Thickness(6, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Style = Themed("Button", "Background=Transparent", "Foreground=@TrayText", "BorderThickness=0", "CornerRadius=6"),
        };
        AutomationProperties.SetName(button, text);
        AutomationProperties.SetAcceleratorKey(button, key);
        return (button, dot);
    }

    public static Button IconButton(string glyph, string name)
    {
        var button = new Button
        {
            Content = Ui.Icon(glyph, 14), Width = 32, Height = 32, Padding = new Thickness(0),
            Style = Themed("Button", "Background=@TrayCard", "Foreground=@TrayText", "BorderBrush=@TrayBorder", "BorderThickness=1", "CornerRadius=6"),
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    public static StackPanel Bottom(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var button in buttons) row.Children.Add(button);
        return row;
    }

    /// <summary>Esc kapatır, yukarı ve aşağı oklar gezdirir, satırda yazan tuş o satırı çalıştırır.</summary>
    public static void HandleKeys(UIElement root, Action close, Func<char, Button?> find) => root.PreviewKeyDown += (_, e) =>
    {
        switch (e.Key)
        {
            case VirtualKey.Escape: close(); break;
            case VirtualKey.Down or VirtualKey.Up:
                FocusManager.TryMoveFocus(e.Key == VirtualKey.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous,
                    new FindNextElementOptions { SearchRoot = root.XamlRoot.Content });
                break;
            default:
                // Sayı tuş takımı da geçerlidir.
                var key = e.Key is >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 ? (char)('0' + (e.Key - VirtualKey.NumberPad0)) : (char)e.Key;
                if (find(key) is not { IsEnabled: true, Visibility: Visibility.Visible } button) return;
                new ButtonAutomationPeer(button).Invoke();
                break;
        }
        e.Handled = true;
    };
}
