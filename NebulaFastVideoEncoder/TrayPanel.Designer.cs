using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace NebulaFastVideoEncoder;

// Yalnızca görünüm; ortak ölçüler TrayLook.cs, davranış TrayPanel.cs içindedir.
partial class TrayPanel
{
    private Grid _root = null!;
    private StackPanel _panel = null!;
    private TextBlock _status = null!;
    private ProgressBar _progress = null!;
    private Button _show = null!, _addFiles = null!, _addFolder = null!, _start = null!, _cancel = null!, _speedReport = null!, _output = null!, _settings = null!, _exit = null!;
    private ThemeSwitch _theme = null!;

    private void InitializeComponent()
    {
        Title = T("Nebula tepsi menüsü");
        _status = TrayLook.Status();
        _progress = new ProgressBar { Maximum = 1 };
        AutomationProperties.SetName(_progress, T("İşle"));
        var header = TrayLook.Header(BuildInfo.Product, _status, _progress);
        _panel = TrayLook.Panel(header);
        _addFiles = TrayLook.Row("\uE8E5", T("Dosya ekle"), "1").Button;
        _addFolder = TrayLook.Row("\uE8F4", T("Klasör ekle"), "2").Button;
        _start = TrayLook.Row("\uE768", T("İşle"), "3").Button;
        _cancel = TrayLook.Row("\uE711", T("İptal"), "3").Button;
        _speedReport = TrayLook.Row("\uE9D9", T("Hız raporu"), "4").Button;
        _show = TrayLook.Row("\uE8A7", T("Pencereyi göster"), "G").Button;
        _output = TrayLook.Row("\uE8DE", T("Çıktı ayarları"), "O").Button;
        _settings = TrayLook.IconButton("\uE713", $"{T("Ayarlar")} (A)");
        _exit = TrayLook.IconButton("\uE7E8", $"{T("Çıkış")} (Q)");
        _theme = new ThemeSwitch(labels: true) { Margin = new Thickness(0, 0, 0, 7) };

        _panel.Children.Add(TrayLook.Card(_addFiles, _addFolder, _start, _cancel, _speedReport));
        _panel.Children.Add(TrayLook.Card(_show, _output));
        _panel.Children.Add(_theme);
        _panel.Children.Add(TrayLook.Bottom(_settings, _exit));
        _root = new Grid { Children = { _panel }, Style = TrayLook.Themed("Grid", "Background=@TrayBackground") };
        Content = _root;
    }
}
