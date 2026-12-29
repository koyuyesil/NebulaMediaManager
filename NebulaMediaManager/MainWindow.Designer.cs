using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NebulaMediaManager;

// Yalnızca görünüm: denetimler, metinler ve yerleşim. Davranış MainWindow.cs, .Editor.cs ve .Shell.cs içindedir.
// WinUI 3'ün görsel tasarımcısı yoktur; bu dosya elle düzenlenir, uygulama çalışırken Hot Reload kullanılabilir.
partial class MainWindow
{
    #region Denetimler

    // Pencere
    private Grid _root = null!;
    private CommandBar _commands = null!;
    private ListView _files = null!;
    private TextBlock _empty = null!;
    private CheckBox _overwrite = null!;
    private InfoBar _message = null!;

    // Komut çubuğu
    private AppBarButton _addFiles = null!, _addFolder = null!, _remove = null!, _start = null!, _cancel = null!;
    private AppBarButton _output = null!, _themeButton = null!, _settingsButton = null!;
    private RadioMenuFlyoutItem[] _themeItems = null!;

    // Akışlar sekmesi
    private Pivot _editor = null!;
    private InfoBar _compatibility = null!;
    private ComboBox _target = null!;
    private TreeView _tree = null!;
    private StackPanel _streamPanel = null!;
    private TextBox _streamTitle = null!, _streamLanguage = null!, _keepLanguages = null!;
    private CheckBox _streamDefault = null!, _streamForced = null!;
    private Button _applyLanguages = null!;

    // Metaveri sekmesi
    private TextBox _tagTitle = null!, _tagArtist = null!, _tagAlbum = null!, _tagDate = null!, _tagGenre = null!, _tagTrack = null!, _tagComment = null!;
    private CheckBox _clean = null!, _id3v1 = null!;
    private Button _musicBrainz = null!, _acoustId = null!, _tmdb = null!;

    // Encode sekmesi
    private ComboBox _mode = null!, _preset = null!, _tune = null!, _burn = null!;
    private Slider _crf = null!;
    private Button _detect = null!;
    private TextBlock _detected = null!;

    #endregion

    private void InitializeComponent()
    {
        Title = "Nebula Media Manager";
        SystemBackdrop = new MicaBackdrop();

        InitializeCommands();
        InitializeStreamsPage();
        InitializeMetadataPage();
        InitializeEncodePage();

        _files = new ListView { SelectionMode = ListViewSelectionMode.Extended };
        _empty = new TextBlock
        {
            Text = "Dosyaları buraya sürükleyin\nveya Dosya ekle'ye dokunun",
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.6,
        };
        _overwrite = new CheckBox { Content = "Kaynağın üzerine yaz" };
        _message = new InfoBar { IsOpen = false };

        // Satırlar: komut çubuğu, içerik, alt bölüm. Sütunlar: dosya listesi, düzenleyici.
        _root = new Grid
        {
            AllowDrop = true,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 260 },
                new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) },
            },
        };
        Place(_commands, row: 0, column: 0, columnSpan: 2);
        Place(_files, row: 1, column: 0);
        Place(_empty, row: 1, column: 0);
        Place(_editor, row: 1, column: 1);
        Place(new StackPanel { Margin = new Thickness(12, 4, 12, 8), Children = { _overwrite, _message } }, row: 2, column: 0, columnSpan: 2);
        Content = _root;
    }

    private void InitializeCommands()
    {
        _addFiles = new AppBarButton { Label = "Dosya ekle", Icon = new SymbolIcon(Symbol.OpenFile) };
        _addFolder = new AppBarButton { Label = "Klasör ekle", Icon = new SymbolIcon(Symbol.Folder) };
        _remove = new AppBarButton { Label = "Kaldır", Icon = new SymbolIcon(Symbol.Remove) };
        _start = new AppBarButton { Label = "İşle", Icon = new SymbolIcon(Symbol.Play) };
        _cancel = new AppBarButton { Label = "İptal", Icon = new SymbolIcon(Symbol.Cancel), IsEnabled = false };
        _output = new AppBarButton { Label = "Çıktı klasörü", Icon = new SymbolIcon(Symbol.MoveToFolder) };
        _settingsButton = new AppBarButton { Label = "Ayarlar", Icon = new SymbolIcon(Symbol.Setting) };

        // Sıra AppTheme ile aynıdır.
        _themeItems =
        [
            new RadioMenuFlyoutItem { Text = "Sistem", GroupName = "tema" },
            new RadioMenuFlyoutItem { Text = "Açık", GroupName = "tema" },
            new RadioMenuFlyoutItem { Text = "Koyu", GroupName = "tema" },
        ];
        _themeButton = new AppBarButton
        {
            Label = "Tema",
            Icon = new FontIcon { Glyph = "\uE793" },
            Flyout = new MenuFlyout { Items = { _themeItems[0], _themeItems[1], _themeItems[2] } },
        };

        _commands = new CommandBar
        {
            DefaultLabelPosition = CommandBarDefaultLabelPosition.Right,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = null,
            PrimaryCommands =
            {
                _addFiles, _addFolder, _remove, new AppBarSeparator(),
                _start, _cancel, new AppBarSeparator(),
                _output, _themeButton, _settingsButton,
            },
        };
    }

    private void InitializeStreamsPage()
    {
        _compatibility = new InfoBar { IsOpen = true, IsClosable = false };
        // Sıra Container ile aynıdır.
        _target = new ComboBox
        {
            Header = "Hedef taşıyıcı",
            PlaceholderText = "Yalnızca etiketleri güncelle (yerinde)",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "MKV", "MP4", "WebM", "Opus (yalnızca ses)" },
        };
        _tree = new TreeView { SelectionMode = TreeViewSelectionMode.Multiple, CanDragItems = false, AllowDrop = false };

        _streamTitle = new TextBox { Header = "Parça adı" };
        _streamLanguage = new TextBox { Header = "Dil (tur, eng…)", Width = 160 };
        _streamDefault = new CheckBox { Content = "Varsayılan" };
        _streamForced = new CheckBox { Content = "Zorunlu" };
        _streamPanel = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                _streamTitle, _streamLanguage,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _streamDefault, _streamForced } },
            },
        };

        _keepLanguages = new TextBox { Header = "Tutulacak ses ve altyazı dilleri", PlaceholderText = "tur, eng" };
        _applyLanguages = new Button { Content = "Dil seçimini uygula" };

        _editor = new Pivot { Margin = new Thickness(8, 0, 0, 0) };
        AddPage("Akışlar", new StackPanel
        {
            Children = { _compatibility, _target, _tree, _streamPanel, _keepLanguages, _applyLanguages },
        });
    }

    private void InitializeMetadataPage()
    {
        _tagTitle = new TextBox { Header = "Başlık" };
        _tagArtist = new TextBox { Header = "Sanatçı" };
        _tagAlbum = new TextBox { Header = "Albüm" };
        _tagDate = new TextBox { Header = "Tarih" };
        _tagGenre = new TextBox { Header = "Tür" };
        _tagTrack = new TextBox { Header = "Parça no" };
        _tagComment = new TextBox { Header = "Açıklama" };
        _clean = new CheckBox { Content = "Diğer etiketleri temizle (reklam, encoder, istatistik)" };
        _id3v1 = new CheckBox { Content = "MP3'e uyumluluk için ID3v1 de yaz" };
        _musicBrainz = new Button { Content = "MusicBrainz" };
        _acoustId = new Button { Content = "AcoustID" };
        _tmdb = new Button { Content = "TMDB" };

        AddPage("Metaveri", new StackPanel
        {
            Children =
            {
                _tagTitle, _tagArtist, _tagAlbum, _tagDate, _tagGenre, _tagTrack, _tagComment, _clean, _id3v1,
                new TextBlock { Text = "Çevrimiçi ara", Margin = new Thickness(0, 8, 0, 0) },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _musicBrainz, _acoustId, _tmdb } },
            },
        });
    }

    private void InitializeEncodePage()
    {
        // Sıra EncodeMode ile aynıdır.
        _mode = new ComboBox
        {
            Header = "Kodlama",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "Yalnızca taşıyıcı gerektirirse", "Önerilen durumlarda", "Her zaman" },
        };
        _crf = new Slider { Header = "Kalite (CRF, düşük = daha iyi)", Minimum = 14, Maximum = 28, StepFrequency = 1 };
        _preset = new ComboBox
        {
            Header = "Hız (preset)",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "veryfast", "fast", "medium", "slow", "slower" },
        };
        // Sıra Tune ile aynıdır.
        _tune = new ComboBox
        {
            Header = "Kaynak türü (tune)",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "Belirtilmedi", "Film", "Animasyon", "Grenli film" },
        };
        _detect = new Button { Content = "Kaynağı tespit et" };
        _detected = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.7 };
        _burn = new ComboBox { Header = "Görüntüye gömülecek altyazı (libass)", HorizontalAlignment = HorizontalAlignment.Stretch };

        AddPage("Encode", new StackPanel { Children = { _mode, _crf, _preset, _tune, _detect, _detected, _burn } });
    }

    private void AddPage(string header, StackPanel content)
    {
        content.Spacing = 12;
        content.Padding = new Thickness(0, 0, 16, 16);
        _editor.Items.Add(new PivotItem { Header = header, Content = new ScrollViewer { Content = content } });
    }

    private void Place(FrameworkElement element, int row, int column, int columnSpan = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        _root.Children.Add(element);
    }
}
