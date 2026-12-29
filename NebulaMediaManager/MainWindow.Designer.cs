using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;

namespace NebulaMediaManager;

// Yalnızca görünüm: denetimler, metinler ve yerleşim. Davranış MainWindow.cs, .Editor.cs ve .Shell.cs içindedir.
// WinUI 3'ün görsel tasarımcısı yoktur. Uygulama F5 ile açıkken bu dosyayı değiştirip Hot Reload uygularsanız
// pencere, listedeki dosyalar korunarak hemen yeni haliyle çizilir.
partial class MainWindow
{
    #region Denetimler

    private Grid _root = null!, _work = null!, _editor = null!;
    private TitleBar _titleBar = null!;
    private Button _themeButton = null!, _settingsButton = null!;
    private RadioMenuFlyoutItem[] _themeItems = null!;

    // Boş ekran
    private Grid _empty = null!;
    private Button _emptyFiles = null!, _emptyFolder = null!;

    // Dosya listesi
    private Grid _listPane = null!;
    private SelectorBar _filter = null!;
    private SelectorBarItem _filterAll = null!, _filterFix = null!, _filterApproved = null!;
    private Button _addFiles = null!, _addFolder = null!, _remove = null!, _recommendAll = null!;
    private ToggleButton _multiSelect = null!;
    private Button _selectAll = null!;
    private TextBlock _selectAllText = null!;
    private ListView _files = null!;

    // Düzenleyici
    private TextBlock _title = null!, _subtitle = null!;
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

    // Alt çubuk
    private Border _actionBar = null!;
    private InfoBar _message = null!;
    private Button _output = null!, _start = null!, _cancel = null!;
    private TextBlock _outputText = null!, _queueText = null!;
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
            },
        };
        Place(_titleBar, 0);
        Place(_empty, 1);
        Place(_work, 1);
        Place(_message, 2);
        Place(_actionBar, 3);
        Content = _root;
    }

    private void InitializeTitleBar()
    {
        // Sıra AppTheme ile aynıdır.
        _themeItems =
        [
            new RadioMenuFlyoutItem { Text = "Sistem", GroupName = "tema" },
            new RadioMenuFlyoutItem { Text = "Açık", GroupName = "tema" },
            new RadioMenuFlyoutItem { Text = "Koyu", GroupName = "tema" },
        ];
        _themeButton = Ui.Labeled(new Button
        {
            Content = Ui.Icon("\uE793"),
            Style = SubtleButton(),
            Flyout = new MenuFlyout { Items = { _themeItems[0], _themeItems[1], _themeItems[2] } },
        }, "Tema");
        _settingsButton = Ui.Labeled(new Button { Content = Ui.Icon("\uE713"), Style = SubtleButton() }, "Ayarlar (Ctrl+,)");
        _titleBar = new TitleBar
        {
            Title = "Nebula Media Manager",
            IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "app.ico"))) },
            RightHeader = Ui.Row(_themeButton, _settingsButton),
        };
    }

    private void InitializeEmptyView()
    {
        _emptyFiles = new Button { Content = "Dosya seç", Style = AccentButton(), MinWidth = 140, MinHeight = 40 };
        _emptyFolder = new Button { Content = "Klasör seç", MinWidth = 140, MinHeight = 40 };

        var title = Ui.Text("Videolarını buraya bırak", "Title");
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var detail = Ui.Secondary("MKV, MP4, WebM, Opus, MP3 ve daha fazlası. Dosyalar bilgisayarından çıkmaz.");
        detail.HorizontalAlignment = HorizontalAlignment.Center;
        var buttons = Ui.Row(_emptyFiles, _emptyFolder);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        var features = Ui.Columns(24,
            (Feature("\uE9D9", "Sorunu gösterir", "Hangi dosyanın neden oynamadığını açıkça yazar."), 1),
            (Feature("\uE945", "Kodlamadan düzeltir", "Kaliteyi bozmadan, çoğu zaman saniyeler içinde."), 1),
            (Feature("\uE8EC", "Topluca düzenler", "Etiket, dil ve altyazıları bir kerede değiştirir."), 1));
        features.Margin = new Thickness(0, 24, 0, 0);

        var content = Ui.Column(16, Ui.Icon("\uE896", 48), title, detail, buttons, features);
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

    private static StackPanel Feature(string glyph, string title, string text) => Ui.Column(4, new FontIcon
        { Glyph = glyph, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Left }, Ui.Text(title, "BodyStrong"), Ui.Secondary(text));

    private void InitializeFileList()
    {
        _addFiles = Ui.Labeled(new Button { Content = Ui.Icon("\uE710"), Style = SubtleButton() }, "Dosya ekle (Ctrl+O)");
        _addFolder = Ui.Labeled(new Button { Content = Ui.Icon("\uE8F4"), Style = SubtleButton() }, "Klasör ekle (Ctrl+Shift+O)");
        _multiSelect = Ui.Labeled(new ToggleButton { Content = Ui.Icon("\uE762"), MinWidth = 40, MinHeight = 40, Background = null, BorderThickness = new Thickness(0) }, "Çoklu seçim");
        _selectAllText = new TextBlock { Text = "Tümünü seç" };
        _selectAll = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE8B3"), _selectAllText), Style = SubtleButton() }, "Tümünü seç (Ctrl+A)");
        _remove = Ui.Labeled(new Button { Content = Ui.Icon("\uE74D"), Style = SubtleButton() }, "Listeden kaldır (Delete)");

        _filterAll = new SelectorBarItem { Text = "Tümü" };
        _filterFix = new SelectorBarItem { Text = "Düzeltilecek" };
        _filterApproved = new SelectorBarItem { Text = "Onaylı" };
        _filter = new SelectorBar { Items = { _filterAll, _filterFix, _filterApproved }, SelectedItem = _filterAll };

        _files = new ListView { SelectionMode = ListViewSelectionMode.Extended, Padding = new Thickness(4) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_files, "Dosyalar");
        _recommendAll = new Button
        {
            Content = Ui.Row(Ui.Icon("\uE735", 14), new TextBlock { Text = "Hepsine önerilen ayarı uygula" }),
            HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 40, Margin = new Thickness(8),
        };

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_recommendAll, "Hepsine önerilen ayarı uygula");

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
        _applyRecommended = new Button { Content = "Öneriyi uygula" };
        _compatibility = new InfoBar { IsOpen = true, IsClosable = false, ActionButton = _applyRecommended };

        _tabConvert = new SelectorBarItem { Text = "Dönüştür", Icon = Ui.Icon("\uE8AB") };
        _tabTags = new SelectorBarItem { Text = "Etiketler", Icon = Ui.Icon("\uE8EC") };
        _tabAdvanced = new SelectorBarItem { Text = "Gelişmiş", Icon = Ui.Icon("\uE9E9") };
        _tabs = new SelectorBar { Items = { _tabConvert, _tabTags, _tabAdvanced } };

        _pageConvert = Page(BuildConvertPage());
        _pageTags = Page(BuildTagsPage());
        _pageAdvanced = Page(BuildAdvancedPage());

        var header = Ui.Column(8, Ui.Column(0, _title, _subtitle), _compatibility, _tabs);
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
        _audioFormat = Choice("Ses biçimi", "AAC (.m4a)", "MP3", "Opus");
        _audioRate = Choice("Bit hızı", "Otomatik", "96 kb/s", "128 kb/s", "160 kb/s", "192 kb/s", "256 kb/s", "320 kb/s");
        _audioCard = Ui.Card(Ui.Column(8, Ui.Columns(12, (_audioFormat, 1), (_audioRate, 1)),
            Ui.Secondary("Kaynak zaten bu biçimdeyse ve bit hızı daha yüksek değilse ses yeniden kodlanmaz.")));
        _editFormat = Ui.IconButton("\uE70F", "Biçimi düzenle");
        _deleteFormat = Ui.IconButton("\uE74D", "Biçimi sil");
        _customBar = Ui.Row(_editFormat, _deleteFormat);
        _summary = Ui.Text("", "BodyStrong");
        _tree = new StreamTree();
        _multiNote = Ui.Card(Ui.Text("Birden çok dosya seçili. Hedef, dil ve etiket değişiklikleri hepsine uygulanır. Tek tek akış seçmek için bir dosya seçin."));

        _languages = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 150, ItemHeight = 40 };
        _applyLanguages = new Button { Content = "Yalnızca işaretli dilleri tut", MinHeight = 40 };
        _languageCard = Ui.Card(Ui.Column(8, Ui.Text("Dile göre seç", "BodyStrong"),
            Ui.Secondary("Ses ve altyazılara uygulanır. Dili belirtilmemiş parçalar korunur."), _languages, _applyLanguages));

        // Düğmeler kartların üstünde: altta kalsalar küçük pencerede görünmezlerdi.
        var question = Ui.Text("Ne yapmak istiyorsun?", "BodyStrong");
        question.VerticalAlignment = VerticalAlignment.Center;
        var header = Ui.Columns(12, (question, 1), (_customBar, 0));
        header.MinHeight = 40; // düğmeler belirince kartlar kaymaz
        return Ui.Column(8, header, _profiles, _audioCard, _summary, _multiNote, _tree, _languageCard);
    }

    private StackPanel BuildTagsPage()
    {
        _tagTitle = new TextBox { Header = "Başlık" };
        _tagArtist = new TextBox { Header = "Sanatçı" };
        _tagAlbum = new TextBox { Header = "Albüm" };
        _tagDate = new TextBox { Header = "Tarih" };
        _tagGenre = new TextBox { Header = "Tür" };
        _tagTrack = new TextBox { Header = "Parça no" };
        _tagComment = new TextBox { Header = "Açıklama", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160 };
        _clean = new CheckBox { Content = "Diğer etiketleri temizle (reklam, encoder, istatistik)" };
        _id3v1 = new CheckBox { Content = "MP3'e uyumluluk için ID3v1 de yaz" };
        _musicBrainz = Ui.IconButton("\uE8D6", "Müzik ara");
        _acoustId = Ui.IconButton("\uE928", "Sesten tanı");
        _tmdb = Ui.IconButton("\uE8B2", "Film/dizi ara");
        ToolTipService.SetToolTip(_musicBrainz, "MusicBrainz");
        ToolTipService.SetToolTip(_acoustId, "AcoustID, API anahtarı gerekir");
        ToolTipService.SetToolTip(_tmdb, "TMDB, API anahtarı gerekir");
        _searching = new ProgressRing { IsActive = false, Width = 20, Height = 20 };

        return Ui.Column(12,
            Ui.Card(Ui.Column(8, Ui.Text("Bilgileri otomatik doldur", "BodyStrong"),
                Ui.Secondary("Sonuçları sen seçersin; İşle'ye basmadan dosyaya yazılmaz."),
                Ui.Row(_musicBrainz, _acoustId, _tmdb, _searching))),
            Ui.Card(Ui.Column(12, _tagTitle, Ui.Columns(12, (_tagArtist, 1), (_tagAlbum, 1)),
                Ui.Columns(12, (_tagDate, 1), (_tagGenre, 1), (_tagTrack, 1)), _tagComment)),
            Ui.Card(Ui.Column(4, _clean, _id3v1)));
    }

    private StackPanel BuildAdvancedPage()
    {
        // Sıralar Container, EncodeMode ve Tune ile aynıdır.
        _target = Choice("Taşıyıcı", "MKV", "MP4", "WebM", "Opus (yalnızca ses)", "AAC / M4A (yalnızca ses)", "MP3 (yalnızca ses)");
        _mode = Choice("Video ne zaman yeniden kodlansın?", "Yalnızca taşıyıcı gerektirirse", "Önerilen durumlarda", "Her zaman");
        _crf = new Slider { Header = "Kalite", Minimum = 14, Maximum = 28, StepFrequency = 1, IsThumbToolTipEnabled = false };
        _crfText = Ui.Secondary();
        _preset = Choice("Hız", PresetNames);
        _tune = Choice("Kaynak türü", "Belirtilmedi", "Film", "Animasyon", "Grenli film");
        _detect = new Button { Content = "Kaynağı tespit et", VerticalAlignment = VerticalAlignment.Bottom };
        _detected = Ui.Secondary();
        _burn = Choice("Görüntüye gömülecek altyazı");
        _reset = new Button { Content = "Bu dosyanın ayarlarını sıfırla", MinHeight = 40 };

        return Ui.Column(12,
            Ui.Card(Ui.Column(12, Ui.Text("Hedef", "BodyStrong"), _target, _mode)),
            Ui.Card(Ui.Column(12, Ui.Text("Video kalitesi", "BodyStrong"), Ui.Column(0, _crf, _crfText), _preset, Ui.Columns(8, (_tune, 1), (_detect, 0)), _detected)),
            Ui.Card(Ui.Column(8, Ui.Text("Altyazıyı göm", "BodyStrong"),
                Ui.Secondary("Altyazı kapatılamaz hale gelir ve video yeniden kodlanır. Altyazı göstermeyen cihazlar içindir."), _burn)),
            _reset);
    }

    private void InitializeActionBar()
    {
        _outputText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 130 };
        _output = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE8DE"), _outputText), MinHeight = 40, VerticalAlignment = VerticalAlignment.Bottom }, "Çıktı ayarları");
        _naming = new ComboBox { Header = "Dosya adı", Width = 200 }; // seçenekler MainWindow.Output.cs içinde
        _overwrite = new ToggleSwitch { OnContent = "Üzerine yaz", OffContent = "Yeni dosya oluştur", VerticalAlignment = VerticalAlignment.Bottom };
        ToolTipService.SetToolTip(_overwrite, "Açıkken, uzantı aynıysa kaynak dosya doğrulandıktan sonra değiştirilir. Başka klasör veya ad düzeni seçiliyken kullanılamaz.");
        _queueText = Ui.Secondary();
        _queueText.VerticalAlignment = VerticalAlignment.Center;
        _start = new Button
        {
            Content = Ui.Row(Ui.Icon("\uE768"), new TextBlock { Text = "İşle", FontWeight = FontWeights.SemiBold }),
            Style = AccentButton(), MinWidth = 140, MinHeight = 44,
        };
        Ui.Labeled(_start, "İşle (Ctrl+Enter)");
        _cancel = Ui.Labeled(new Button { Content = Ui.Row(Ui.Icon("\uE711"), new TextBlock { Text = "İptal" }), MinWidth = 140, MinHeight = 44 }, "İptal (Esc)");
        _progress = new ProgressBar { Maximum = 1, Visibility = Visibility.Collapsed };

        _runPart = Ui.Columns(16, (_queueText, 1), (_start, 0), (_cancel, 0));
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
            Child = Ui.Column(8, _progress, _actions),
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
