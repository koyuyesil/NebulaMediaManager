using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;

namespace NebulaFastVideoEncoder;

// Yalnızca görünüm: denetimler, metinler ve yerleşim. Davranış MainWindow.cs, .Editor.cs ve .Shell.cs içindedir.
// WinUI 3'ün görsel tasarımcısı yoktur. Uygulama F5 ile açıkken bu dosyayı değiştirip Hot Reload uygularsanız
// pencere, listedeki dosyalar korunarak hemen yeni haliyle çizilir.
partial class MainWindow
{
    #region Denetimler

    private Grid _root = null!, _work = null!, _editor = null!;
    private TitleBar _titleBar = null!;
    private ThemeSwitch _theme = null!;
    private Button _about = null!, _settingsButton = null!;

    // Boş ekran
    private Grid _empty = null!;
    private Button _emptyFiles = null!, _emptyFolder = null!;

    // Dosya listesi
    private Grid _listPane = null!;
    private SelectorBar _filter = null!;
    private SelectorBarItem _filterAll = null!, _filterFix = null!, _filterUniversal = null!;
    private Button _addFiles = null!, _addFolder = null!, _remove = null!, _recommendAll = null!;
    private ToggleButton _multiSelect = null!;
    private Button _selectAll = null!;
    private TextBlock _selectAllText = null!;
    private ListView _files = null!;

    // Düzenleyici
    private TextBlock _title = null!, _subtitle = null!;
    private StackPanel _badges = null!;
    private InfoBar _compatibility = null!;
    private Button _applyRecommended = null!;
    private SelectorBar _tabs = null!;
    private SelectorBarItem _tabConvert = null!, _tabTags = null!, _tabAdvanced = null!;
    private ScrollViewer _pageConvert = null!, _pageTags = null!, _pageAdvanced = null!;

    // Dönüştür
    private VariableSizedWrapGrid _profiles = null!;
    private Border _audioCard = null!;
    private ComboBox _audioFormat = null!, _audioRate = null!;
    private StackPanel _customBar = null!;
    private Button _editFormat = null!, _deleteFormat = null!;
    private TextBlock _summary = null!;
    private StreamTree _tree = null!;
    private Border _multiNote = null!;
    private Border _languageCard = null!;
    private VariableSizedWrapGrid _languages = null!;
    private Button _applyLanguages = null!;

    // Etiketler
    private TextBox _tagTitle = null!, _tagArtist = null!, _tagAlbum = null!, _tagDate = null!, _tagGenre = null!, _tagTrack = null!, _tagComment = null!;
    private CheckBox _clean = null!, _id3v1 = null!;
    private Button _musicBrainz = null!, _acoustId = null!, _tmdb = null!;
    private ProgressRing _searching = null!;

    // Gelişmiş
    private ComboBox _target = null!, _mode = null!, _preset = null!, _tune = null!, _burn = null!;
    private Slider _crf = null!;
    private TextBlock _crfText = null!, _detected = null!;
    private Button _detect = null!, _reset = null!;
    private InfoBar _gpuInfo = null!;
    private ComboBox _encodeOn = null!;
    private StackPanel _gpuStates = null!;
    private Button _gpuRetry = null!, _gpuCopy = null!, _speedReport = null!;
    private TextBlock _gpuNone = null!;

    // Alt çubuk
    private Border _actionBar = null!, _statusBar = null!;
    private InfoBar _message = null!;
    private Button _output = null!, _start = null!, _cancel = null!;
    private TextBlock _outputText = null!, _queueText = null!, _encoderText = null!;
    private ComboBox _naming = null!;
    private Grid _actions = null!, _runPart = null!;
    private ToggleSwitch _overwrite = null!;
    private ProgressBar _progress = null!;

    #endregion

    private void InitializeComponent()
    {
        InitializeTitleBar();
        InitializeEmptyView();
        InitializeFileList();
        InitializeEditor();
        InitializeActionBar();

        _work = new Grid { ColumnSpacing = 12, RowSpacing = 12, Padding = new Thickness(16, 4, 16, 0), Children = { _listPane, _editor } };
        _message = new InfoBar { IsOpen = false, Margin = new Thickness(16, 8, 16, 0) };

        _root = new Grid
        {
            AllowDrop = true,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
            },
        };
        Place(_titleBar, 0);
        Place(_empty, 1);
        Place(_work, 1);
        Place(_message, 2);
        Place(_actionBar, 3);
        Place(_statusBar, 4);
        Content = _root;
    }

    private void InitializeTitleBar()
    {
        _theme = new ThemeSwitch(labels: false);
        _about = Ui.Labeled(new Button { Content = Ui.Icon("\uE946"), Style = SubtleButton() }, T("Hakkında ve lisanslar"));
        _settingsButton = Ui.Labeled(new Button { Content = Ui.Icon("\uE713"), Style = SubtleButton() }, T("Ayarlar (Ctrl+,)"));
        var buttons = Ui.Row(_theme, _about, _settingsButton);
        buttons.Spacing = 4;
        buttons.VerticalAlignment = VerticalAlignment.Center;
        _titleBar = new TitleBar
        {
            IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "app.ico"))) },
            RightHeader = buttons,
        };
    }

    private void InitializeEmptyView()
    {
        _emptyFiles = new Button { Content = T("Dosya seç"), Style = AccentButton(), MinWidth = 140, MinHeight = 40 };
        _emptyFolder = new Button { Content = T("Klasör seç"), MinWidth = 140, MinHeight = 40 };

        var title = Ui.Text(T("Videolarını buraya bırak"), "Title");
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var detail = Ui.Secondary(T("MKV, MP4, WebM, Opus, MP3 ve daha fazlası. Dosyalar bilgisayarından çıkmaz."));
        detail.HorizontalAlignment = HorizontalAlignment.Center;
        var buttons = Ui.Row(_emptyFiles, _emptyFolder);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        var features = Ui.Columns(24,
            (Feature("\uE9D9", Palette.Blue, T("Sorunu gösterir"), T("Hangi dosyanın neden oynamadığını açıkça yazar.")), 1),
            (Feature("\uE945", Palette.Orange, T("Kodlamadan düzeltir"), T("Kaliteyi bozmadan, çoğu zaman saniyeler içinde.")), 1),
            (Feature("\uE8EC", Palette.Teal, T("Topluca düzenler"), T("Etiket, dil ve altyazıları bir kerede değiştirir.")), 1));
        features.Margin = new Thickness(0, 24, 0, 0);

        var hero = Ui.Tile("\uE896", Palette.Violet, 72);
        hero.CornerRadius = new CornerRadius(20);
        hero.HorizontalAlignment = HorizontalAlignment.Center;
        var content = Ui.Column(16, hero, title, detail, buttons, features);
        content.MaxWidth = 720;
        content.Padding = new Thickness(32);
        content.VerticalAlignment = VerticalAlignment.Center;
        _empty = new Grid
        {
            Margin = new Thickness(24, 8, 24, 24),
            Children =
            {
                new Rectangle
                {
                    Style = Ui.Themed("Rectangle", "Stroke=@ControlStrongStrokeColorDefaultBrush", "Fill=@CardBackgroundFillColorDefaultBrush"),
                    StrokeDashArray = [4, 4], StrokeThickness = 1.5, RadiusX = 12, RadiusY = 12,
                },
                content,
            },
        };
    }

    private static StackPanel Feature(string glyph, Windows.UI.Color color, string title, string text) => Ui.Column(4, Ui.Tile(glyph, color), Ui.Text(title, "BodyStrong"), Ui.Secondary(text));

    private void InitializeFileList()
    {
        _addFiles = Ui.Labeled(new Button { Content = Ui.Icon("\uE710"), Style = SubtleButton() }, T("Dosya ekle (Ctrl+O)"));
        _addFolder = Ui.Labeled(new Button { Content = Ui.Icon("\uE8F4"), Style = SubtleButton() }, T("Klasör ekle (Ctrl+Shift+O)"));
        _multiSelect = Ui.Labeled(new ToggleButton { Content = Ui.Icon("\uE762"), MinWidth = 40, MinHeight = 40, Background = null, BorderThickness = new Thickness(0) }, T("Çoklu seçim"));
        _selectAllText = new TextBlock { Text = T("Tümünü seç") };
        _selectAll = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE8B3"), _selectAllText), Style = SubtleButton() }, T("Tümünü seç (Ctrl+A)"));
        _remove = Ui.Labeled(new Button { Content = Ui.Icon("\uE74D"), Style = SubtleButton() }, T("Listeden kaldır (Delete)"));

        _filterAll = new SelectorBarItem { Text = T("Tümü") };
        _filterFix = new SelectorBarItem { Text = T("Düzeltilecek") };
        _filterUniversal = new SelectorBarItem();
        _filter = new SelectorBar { Items = { _filterAll, _filterFix, _filterUniversal }, SelectedItem = _filterAll };

        _files = new ListView { SelectionMode = ListViewSelectionMode.Extended, Padding = new Thickness(4) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_files, T("Dosyalar"));
        _recommendAll = new Button
        {
            Content = Ui.Row(Ui.Icon("\uE735", 14), new TextBlock { Text = T("Hepsine önerilen ayarı uygula") }),
            HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 40, Margin = new Thickness(8),
        };

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_recommendAll, T("Hepsine önerilen ayarı uygula"));

        var tools = Ui.Row(_addFiles, _addFolder, _remove, _multiSelect, _selectAll);
        tools.Spacing = 0;
        tools.Margin = new Thickness(4, 4, 4, 0);
        var list = Ui.Card(_files, 0);
        _listPane = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
            },
        };
        foreach (var (element, row) in new (FrameworkElement, int)[] { (tools, 0), (_filter, 1), (list, 2), (_recommendAll, 3) })
        {
            Grid.SetRow(element, row);
            _listPane.Children.Add(element);
        }
    }

    private void InitializeEditor()
    {
        _title = Ui.Text("", "Subtitle");
        _title.TextWrapping = TextWrapping.NoWrap;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _subtitle = Ui.Secondary();
        _badges = Ui.Row();
        _applyRecommended = new Button { Content = T("Öneriyi uygula") };
        _compatibility = new InfoBar { IsOpen = true, IsClosable = false, ActionButton = _applyRecommended };

        _tabConvert = new SelectorBarItem { Text = T("Dönüştür"), Icon = Ui.Icon("\uE8AB") };
        _tabTags = new SelectorBarItem { Text = T("Etiketler"), Icon = Ui.Icon("\uE8EC") };
        _tabAdvanced = new SelectorBarItem { Text = T("Gelişmiş"), Icon = Ui.Icon("\uE9E9") };
        _tabs = new SelectorBar { Items = { _tabConvert, _tabTags, _tabAdvanced } };

        _pageConvert = Page(BuildConvertPage());
        _pageTags = Page(BuildTagsPage());
        _pageAdvanced = Page(BuildAdvancedPage());

        var header = Ui.Column(8, Ui.Column(0, _title, _subtitle), _badges, _compatibility, _tabs);
        _editor = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } },
            Children = { header },
        };
        foreach (var page in new[] { _pageConvert, _pageTags, _pageAdvanced })
        {
            Grid.SetRow(page, 1);
            _editor.Children.Add(page);
        }
    }

    private StackPanel BuildConvertPage()
    {
        _profiles = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 142, ItemHeight = 132 };
        // Sıra AudioContainers ve AudioRates ile aynıdır.
        _audioFormat = Choice(T("Ses biçimi"), "AAC (.m4a)", "MP3", "Opus");
        _audioRate = Choice(T("Bit hızı"), T("Otomatik"), "96 kb/s", "128 kb/s", "160 kb/s", "192 kb/s", "256 kb/s", "320 kb/s");
        _audioCard = Ui.Card(Ui.Column(8, Ui.Columns(12, (_audioFormat, 1), (_audioRate, 1)),
            Ui.Secondary(T("Kaynak zaten bu biçimdeyse ve bit hızı daha yüksek değilse ses yeniden kodlanmaz."))));
        _editFormat = Ui.IconButton("\uE70F", T("Biçimi düzenle"));
        _deleteFormat = Ui.IconButton("\uE74D", T("Biçimi sil"));
        _customBar = Ui.Row(_editFormat, _deleteFormat);
        _summary = Ui.Text("", "BodyStrong");
        _tree = new StreamTree();
        _multiNote = Ui.Card(Ui.Text(T("Birden çok dosya seçili. Hedef, dil ve etiket değişiklikleri hepsine uygulanır. Tek tek akış seçmek için bir dosya seçin.")));

        _languages = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 150, ItemHeight = 40 };
        _applyLanguages = new Button { Content = T("Yalnızca işaretli dilleri tut"), MinHeight = 40 };
        _languageCard = Ui.Card(Ui.Column(8, Ui.Text(T("Dile göre seç"), "BodyStrong"),
            Ui.Secondary(T("Ses ve altyazılara uygulanır. Dili belirtilmemiş parçalar korunur.")), _languages, _applyLanguages));

        // Düğmeler kartların üstünde: altta kalsalar küçük pencerede görünmezlerdi.
        var question = Ui.Text(T("Ne yapmak istiyorsun?"), "BodyStrong");
        question.VerticalAlignment = VerticalAlignment.Center;
        var header = Ui.Columns(12, (question, 1), (_customBar, 0));
        header.MinHeight = 40; // düğmeler belirince kartlar kaymaz
        return Ui.Column(8, header, _profiles, _audioCard, _summary, _multiNote, _tree, _languageCard);
    }

    private StackPanel BuildTagsPage()
    {
        _tagTitle = new TextBox { Header = T("Başlık") };
        _tagArtist = new TextBox { Header = T("Sanatçı") };
        _tagAlbum = new TextBox { Header = T("Albüm") };
        _tagDate = new TextBox { Header = T("Tarih") };
        _tagGenre = new TextBox { Header = T("Tür") };
        _tagTrack = new TextBox { Header = T("Parça no") };
        _tagComment = new TextBox { Header = T("Açıklama"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160 };
        _clean = new CheckBox { Content = T("Diğer etiketleri temizle (reklam, encoder, istatistik)") };
        _id3v1 = new CheckBox { Content = T("MP3'e uyumluluk için ID3v1 de yaz") };
        _musicBrainz = Ui.IconButton("\uE8D6", T("Müzik ara"));
        _acoustId = Ui.IconButton("\uE928", T("Sesten tanı"));
        _tmdb = Ui.IconButton("\uE8B2", T("Film/dizi ara"));
        ToolTipService.SetToolTip(_musicBrainz, "MusicBrainz");
        ToolTipService.SetToolTip(_acoustId, T("AcoustID, API anahtarı gerekir"));
        ToolTipService.SetToolTip(_tmdb, T("TMDB, API anahtarı gerekir"));
        _searching = new ProgressRing { IsActive = false, Width = 20, Height = 20 };

        return Ui.Column(12,
            Ui.Card(Ui.Column(8, Ui.Text(T("Bilgileri otomatik doldur"), "BodyStrong"),
                Ui.Secondary(T("Sonuçları sen seçersin; İşle'ye basmadan dosyaya yazılmaz.")),
                Ui.Row(_musicBrainz, _acoustId, _tmdb, _searching))),
            Ui.Card(Ui.Column(12, _tagTitle, Ui.Columns(12, (_tagArtist, 1), (_tagAlbum, 1)),
                Ui.Columns(12, (_tagDate, 1), (_tagGenre, 1), (_tagTrack, 1)), _tagComment)),
            Ui.Card(Ui.Column(4, _clean, _id3v1)));
    }

    private StackPanel BuildAdvancedPage()
    {
        // Sıralar Container, EncodeMode ve Tune ile aynıdır.
        _target = Choice(T("Taşıyıcı"), "MKV", "MP4", "WebM", T("Opus (yalnızca ses)"), T("AAC / M4A (yalnızca ses)"), T("MP3 (yalnızca ses)"));
        _mode = Choice(T("Video ne zaman yeniden kodlansın?"), T("Yalnızca taşıyıcı gerektirirse"), T("Önerilen durumlarda"), T("Her zaman"));
        _crf = new Slider { Header = T("Kalite"), Minimum = 14, Maximum = 28, StepFrequency = 1, IsThumbToolTipEnabled = false };
        _crfText = Ui.Secondary();
        _preset = Choice(T("Hız"), PresetNames);
        _tune = Choice(T("Kaynak türü"), T("Belirtilmedi"), T("Film"), T("Animasyon"), T("Grenli film"));
        _detect = new Button { Content = T("Kaynağı tespit et"), VerticalAlignment = VerticalAlignment.Bottom };
        _detected = Ui.Secondary();
        _gpuInfo = GpuInfo();
        _encodeOn = Choice(T("Videoyu kodlayan"));
        _gpuNone = Ui.Secondary();
        _gpuStates = Ui.Column(8);
        _gpuRetry = Ui.IconButton("\uE72C", T("Yeniden dene"));
        _gpuCopy = Ui.IconButton("\uE8C8", T("Ayrıntıyı kopyala"));
        _speedReport = Ui.IconButton("\uE9D9", T("Hız raporu"));
        _burn = Choice(T("Görüntüye gömülecek altyazı"));
        _reset = new Button { Content = T("Bu dosyanın ayarlarını sıfırla"), MinHeight = 40 };

        return Ui.Column(12,
            Ui.Card(Ui.Column(12, Ui.Text(T("Hedef"), "BodyStrong"), _target, _mode)),
            Ui.Card(Ui.Column(12, Ui.Text(T("Video kodlama"), "BodyStrong"), _gpuInfo, _encodeOn, _gpuNone, Ui.Column(0, _crf, _crfText), _preset, Ui.Columns(8, (_tune, 1), (_detect, 0)), _detected)),
            Ui.Card(Ui.Column(12, Ui.Text(T("Ekran kartları"), "BodyStrong"), _gpuStates, Ui.Row(_gpuRetry, _gpuCopy), _speedReport)),
            Ui.Card(Ui.Column(8, Ui.Text(T("Altyazıyı göm"), "BodyStrong"),
                Ui.Secondary(T("Yalnızca yoğun efektli fansub altyazıları ve altyazı desteklemeyen oynatıcılar için. Altyazı kapatılamaz hâle gelir ve video yeniden kodlanır.")), _burn)),
            _reset);
    }

    private void InitializeActionBar()
    {
        _outputText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 };
        _output = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE8DE"), _outputText), MinHeight = 40, VerticalAlignment = VerticalAlignment.Bottom }, T("Çıktı ayarları"));
        _naming = new ComboBox { Header = T("Dosya adı"), Width = 200 }; // seçenekler MainWindow.Output.cs içinde
        _overwrite = new ToggleSwitch { OnContent = T("Üzerine yaz"), OffContent = T("Yeni dosya oluştur"), VerticalAlignment = VerticalAlignment.Bottom };
        ToolTipService.SetToolTip(_overwrite, T("Açıkken, uzantı aynıysa kaynak dosya doğrulandıktan sonra değiştirilir. Başka klasör veya ad düzeni seçiliyken kullanılamaz."));
        _queueText = Ui.Secondary();
        _encoderText = Ui.Secondary();
        ToolTipService.SetToolTip(_encoderText, T("Videoyu kodlayan"));
        _start = new Button
        {
            Content = Ui.Row(Ui.Icon("\uE768"), new TextBlock { Text = T("İşle"), FontWeight = FontWeights.SemiBold }),
            Style = AccentButton(), MinWidth = 140, MinHeight = 44,
        };
        Ui.Labeled(_start, T("İşle (Ctrl+Enter)"));
        _cancel = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE711"), new TextBlock { Text = T("İptal") }), MinWidth = 140, MinHeight = 44 }, T("İptal (Esc)"));
        _progress = new ProgressBar { Maximum = 1, Width = 160, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _statusBar = Ui.StatusBar(_queueText, _progress, _encoderText);

        _runPart = Ui.Columns(0, (_start, 0), (_cancel, 0));
        _runPart.HorizontalAlignment = HorizontalAlignment.Right;
        _runPart.VerticalAlignment = VerticalAlignment.Bottom;
        _actions = new Grid
        {
            ColumnSpacing = 16, RowSpacing = 8,
            ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } },
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Auto } },
            Children = { Ui.Row(_output, _naming, _overwrite), _runPart },
        };

        _actionBar = new Border
        {
            Style = Ui.Themed("Border", "Background=@LayerFillColorDefaultBrush", "BorderBrush=@CardStrokeColorDefaultBrush", "BorderThickness=0,1,0,0"),
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(16, 8, 16, 12),
            Child = _actions,
        };
    }

    /// <summary>Geniş pencerede liste solda; dar pencerede (tablet dikey) üstte.</summary>
    private void ArrangePanes(bool wide)
    {
        _work.ColumnDefinitions.Clear();
        _work.RowDefinitions.Clear();
        if (wide)
        {
            _work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 320, MaxWidth = 480 });
            _work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        }
        else
        {
            _work.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            _work.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
        }
        Grid.SetColumn(_editor, wide ? 1 : 0);
        Grid.SetRow(_editor, wide ? 0 : 1);
        // Alt çubuk da geniş pencerede tek satırdır.
        Grid.SetRow(_runPart, wide ? 0 : 1);
        Grid.SetColumn(_runPart, wide ? 1 : 0);
        Grid.SetColumnSpan(_runPart, wide ? 1 : 2);
    }

    private static ScrollViewer Page(StackPanel content)
    {
        content.Padding = new Thickness(0, 12, 12, 12);
        return new ScrollViewer { Content = content, Visibility = Visibility.Collapsed };
    }

    private static ComboBox Choice(string header, params string[] items)
    {
        var box = new ComboBox { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var i in items) box.Items.Add(i);
        return box;
    }

    private static Style AccentButton() => (Style)Application.Current.Resources["AccentButtonStyle"];
    private static Style SubtleButton() => Ui.Themed("Button", "Background=Transparent", "BorderThickness=0", "CornerRadius=4", "MinWidth=40", "MinHeight=40");

    private void Place(FrameworkElement element, int row)
    {
        Grid.SetRow(element, row);
        _root.Children.Add(element);
    }
}
