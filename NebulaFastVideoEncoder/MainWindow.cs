using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using NebulaFastVideoEncoder.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;

namespace NebulaFastVideoEncoder;

/// <summary>Dosya listesi, komutlar ve kuyruk. Görünüm MainWindow.Designer.cs, sağdaki düzenleyici MainWindow.Editor.cs içindedir.</summary>
public sealed partial class MainWindow : Window
{
    private readonly Settings _settings = Settings.Load();
    private readonly HttpClient _http;
    private readonly List<FileItem> _items = [];
    private CancellationTokenSource? _cts;
    private Task? _running;

    private List<FileItem> Selected => _files.SelectedItems.Cast<FileCard>().Select(c => c.Item).ToList();

    public MainWindow(string[] startupFiles)
    {
        _http = OnlineMetadata.CreateHttpClient(_settings);
        Title = BuildInfo.Title;
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        // Küçült, büyüt ve kapat düğmeleri de çubuk kadar yüksek olur; yanlarındaki düğmelerle aynı hizada durur.
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;
        Use(_settings.Language);
        InitializeShell();
        BuildView();
        HotReload.Updated += () => DispatcherQueue.TryEnqueue(BuildView);
        // Pencere içi iletişim kutusu ancak görünüm yüklenince açılabilir.
        _root.Loaded += Start;
        void Start(object sender, RoutedEventArgs e)
        {
            ((FrameworkElement)sender).Loaded -= Start;
            Run(() => StartAsync(startupFiles));
        }
    }

    /// <summary>Görünümü kurar. Hot Reload sonrasında dosyalar ve seçim korunarak yeniden çağrılır.</summary>
    private void BuildView()
    {
        var selected = _files is null ? [] : Selected;
        InitializeComponent();
        SetTitleBar(_titleBar);
        _titleBar.SizeChanged += (_, e) => ShowTitle(e.NewSize.Width);
        ConnectList();
        ConnectEditor();
        _theme.Selected += SetTheme;
        ApplyTheme();
        ShowOutput();
        FillList(selected);
        SetBusy(_cts is not null);
    }

    /// <summary>Dar pencerede başlık kısalır; yoksa sağdaki düğmeler pencerenin dışına taşar.</summary>
    private void ShowTitle(double width)
    {
        _titleBar.Title = width >= 820 ? BuildInfo.Name : BuildInfo.Product;
        _titleBar.Subtitle = width >= 1060 ? BuildInfo.Build : "";
        Title = BuildInfo.Title; // üst çubuk pencere başlığını kendi metniyle değiştirir; görev çubuğunda tamamı görünsün
    }

    private void ConnectList()
    {
        _addFiles.Click += (_, _) => Run(PickFilesAsync);
        _emptyFiles.Click += (_, _) => Run(PickFilesAsync);
        _addFolder.Click += (_, _) => Run(PickFolderAsync);
        _emptyFolder.Click += (_, _) => Run(PickFolderAsync);
        _remove.Click += (_, _) => RemoveSelected();
        _start.Click += (_, _) => StartProcessing();
        _cancel.Click += (_, _) => _cts?.Cancel();
        _output.Click += (_, _) => Run(ShowOutputAsync);
        _naming.SelectionChanged += (_, _) => { if (!_fillingNames) DispatcherQueue.TryEnqueue(ChangeNaming); };
        _about.Click += (_, _) => Run(ShowAboutAsync);
        _settingsButton.Click += (_, _) => Run(ShowSettingsAsync);
        _recommendAll.Click += (_, _) => RecommendAll();
        _multiSelect.Click += (_, _) => ShowCheckBoxes(_multiSelect.IsChecked == true);
        _selectAll.Click += (_, _) =>
        {
            bool all = _files.SelectedItems.Count == _files.Items.Count;
            // Kutucuklar görünür olmazsa dokunmatikte tek tek çıkarmak mümkün olmaz.
            ShowCheckBoxes(!all);
            if (all) _files.SelectedIndex = 0; else _files.SelectAll();
        };
        _filter.SelectionChanged += (_, _) => FillList(Selected);
        _files.SelectionChanged += (_, _) => { UpdateSelectAll(); LoadEditor(); };

        Shortcut(VirtualKey.O, VirtualKeyModifiers.Control, () => Run(PickFilesAsync));
        Shortcut(VirtualKey.O, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => Run(PickFolderAsync));
        Shortcut(VirtualKey.Enter, VirtualKeyModifiers.Control, StartProcessing);
        Shortcut((VirtualKey)188, VirtualKeyModifiers.Control, () => Run(ShowSettingsAsync));
        // Delete yalnızca liste odaktayken çalışır; metin kutusunda karakter siler.
        _files.KeyDown += (_, e) => { if (e.Key == VirtualKey.Delete && _cts is null) { RemoveSelected(); e.Handled = true; } };
        Shortcut(VirtualKey.Escape, VirtualKeyModifiers.None, () => _cts?.Cancel());

        _root.SizeChanged += (_, e) => { if (e.PreviousSize.Width == 0 || e.NewSize.Width >= 900 != e.PreviousSize.Width >= 900) ArrangePanes(e.NewSize.Width >= 900); };
        _root.DragOver += (_, e) =>
        {
            e.AcceptedOperation = _cts is null ? DataPackageOperation.Copy : DataPackageOperation.None;
            if (e.DragUIOverride is { } ui) ui.Caption = T("Listeye ekle");
        };
        _root.Drop += (_, e) => Run(async () =>
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            var items = await e.DataView.GetStorageItemsAsync();
            await AddAsync(items.SelectMany(i => i is StorageFolder f ? MediaIn(f.Path) : new[] { i.Path }));
        });
    }

    private void ShowCheckBoxes(bool on)
    {
        _multiSelect.IsChecked = on;
        _files.SelectionMode = on ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Extended;
    }

    private void Shortcut(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, e) => { e.Handled = true; action(); };
        _root.KeyboardAccelerators.Add(accelerator);
        _root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }

    /// <summary>Olay işleyicilerindeki hataları yutmak yerine gösterir.</summary>
    private async void Run(Func<Task> action)
    {
        try { await action(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { Show(e.Message, InfoBarSeverity.Error); }
    }

    private void Show(string text, InfoBarSeverity severity, string? revealPath = null)
    {
        _message.Message = text;
        _message.Severity = severity;
        _message.ActionButton = null;
        if (revealPath is not null)
        {
            var open = new Button { Content = T("Klasörde göster") };
            open.Click += (_, _) => Reveal(revealPath);
            _message.ActionButton = open;
        }
        _message.IsOpen = true;
    }

    private static void Reveal(string path) => Process.Start("explorer.exe", $"/select,\"{path}\"");

    private async Task PickFilesAsync()
    {
        if (_cts is not null) return;
        var picker = new FileOpenPicker(AppWindow.Id);
        foreach (var e in Formats.Extensions) picker.FileTypeFilter.Add(e);
        await AddAsync((await picker.PickMultipleFilesAsync()).Select(f => f.Path));
    }

    private async Task PickFolderAsync()
    {
        if (_cts is not null) return;
        if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is { } folder) await AddAsync(MediaIn(folder.Path));
    }

    private static IEnumerable<string> MediaIn(string folder) => Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(f => Formats.Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).Order();

    private async Task AddAsync(IEnumerable<string> paths)
    {
        var files = paths.ToList();
        if (files.Count == 0) return;
        // Dosyanın akışlarını tanımak için de FFmpeg gerekir.
        if (!FfmpegInstaller.IsInstalled) await ShowWelcomeAsync();
        if (!FfmpegInstaller.IsInstalled) { Show(T("Dosya eklemek için FFmpeg gerekir. Yeniden dosya eklersen indirme penceresi açılır."), InfoBarSeverity.Warning); return; }
        var errors = new List<string>();
        foreach (var path in files)
        {
            if (_items.Any(i => i.Job.File.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;
            try
            {
                var item = new FileItem(await MediaAnalyzer.AnalyzeAsync(path));
                item.Job.Gpu = _gpu;
                item.Changed += () => ItemChanged(item);
                _items.Add(item);
                FillList(Selected is { Count: > 0 } current ? current : [item]);
                _ = LoadThumbnailAsync(item);
            }
            catch (Exception e) { errors.Add($"{Path.GetFileName(path)}: {e.Message}"); }
        }
        if (errors.Count > 0) Show(string.Join('\n', errors), InfoBarSeverity.Warning);
    }

    private async Task LoadThumbnailAsync(FileItem item)
    {
        try { item.Thumbnail = await Thumbnails.CreateAsync(item.Job.File); }
        catch (Exception e) when (e is IOException or FfmpegException or System.ComponentModel.Win32Exception) { return; } // simge görünür kalır
        CardOf(item)?.Refresh();
    }

    private FileCard? CardOf(FileItem item) => _files.Items.Cast<FileCard>().FirstOrDefault(c => c.Item == item);

    private void ItemChanged(FileItem item)
    {
        CardOf(item)?.Refresh();
        if (item.Progress is null) UpdateQueueText();
    }

    /// <summary>Süzgece uyan dosyaları gösterir ve seçimi korur.</summary>
    private void FillList(List<FileItem> select)
    {
        bool outer = _loading;
        _loading = true;
        var visible = _items.Where(i => _filter.SelectedItem == _filterFix ? i.NeedsAttention
            : _filter.SelectedItem != _filterUniversal || !i.NeedsAttention).ToList();
        for (int i = _files.Items.Count - 1; i >= 0; i--)
            if (!visible.Contains(((FileCard)_files.Items[i]).Item)) _files.Items.RemoveAt(i);
        for (int i = 0; i < visible.Count; i++)
            if (i >= _files.Items.Count || ((FileCard)_files.Items[i]).Item != visible[i]) _files.Items.Insert(i, Card(visible[i]));
        foreach (var card in _files.Items.Cast<FileCard>().Where(c => select.Contains(c.Item) && !_files.SelectedItems.Contains(c)))
            _files.SelectedItems.Add(card);
        if (_files.SelectedItems.Count == 0 && _files.Items.Count > 0) _files.SelectedItems.Add(_files.Items[0]);
        _loading = outer;

        int fix = _items.Count(i => i.NeedsAttention);
        int universal = _items.Count - fix;
        (_filterAll.Text, _filterFix.Text, _filterUniversal.Text) = (F($"Tümü {_items.Count}"), F($"Düzeltilecek {fix}"), F($"Evrensel {universal}"));
        bool any = _items.Count > 0;
        _empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        _work.Visibility = _actionBar.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        UpdateSelectAll();
        UpdateQueueText();
        LoadEditor();
    }

    private void UpdateSelectAll()
    {
        int count = _files.Items.Count;
        _selectAll.IsEnabled = count > 1;
        bool all = count > 1 && _files.SelectedItems.Count == count;
        _selectAllText.Text = all ? T("Seçimi kaldır") : T("Tümünü seç");
        Ui.Labeled(_selectAll, all ? T("Seçimi kaldır") : T("Tümünü seç (Ctrl+A)"));
    }

    private FileCard Card(FileItem item)
    {
        var card = new FileCard(item);
        var play = new MenuFlyoutItem { Text = T("Oynat"), Icon = Ui.Icon("\uE768") };
        play.Click += (_, _) => Run(() => { Process.Start(new ProcessStartInfo(item.ResultPath ?? item.Job.File.Path) { UseShellExecute = true }); return Task.CompletedTask; });
        var show = new MenuFlyoutItem { Text = T("Klasörde göster"), Icon = Ui.Icon("\uE838") };
        show.Click += (_, _) => Reveal(item.ResultPath ?? item.Job.File.Path);
        var remove = new MenuFlyoutItem { Text = T("Listeden kaldır"), Icon = Ui.Icon("\uE74D") };
        remove.Click += (_, _) => { if (_cts is null) Remove([item]); };
        card.ContextFlyout = new MenuFlyout { Items = { play, show, new MenuFlyoutSeparator(), remove } };
        return card;
    }

    private void RemoveSelected() => Remove(Selected);

    private void Remove(List<FileItem> items)
    {
        foreach (var item in items) _items.Remove(item);
        FillList(Selected.Except(items).ToList());
    }

    private void RecommendAll()
    {
        foreach (var item in _items) if (item.Recommended is { } p && p != item.Profile) item.Apply(p);
        LoadEditor();
        Show(T("Önerilen ayarlar uygulandı. Kontrol edip İşle'ye basabilirsin."), InfoBarSeverity.Informational);
    }

    private List<FileItem> Queue => _items.Where(i => !i.Done && (!i.NothingToDo || WantsRename(i))).ToList();

    private void UpdateQueueText()
    {
        if (_cts is not null) return;
        _recommendAll.Visibility = _items.Count > 1 && _items.Any(i => !i.Done && i.Recommended is { } p && p != i.Profile) ? Visibility.Visible : Visibility.Collapsed;
        var queue = Queue;
        var encodes = queue.Where(i => !i.TagsOnly).Select(i => JobSummary.Of(i.Job)).Where(s => s.EncodesVideo).ToList();
        int encode = encodes.Count;
        ShowEncoder();
        _queueText.Text = _items.Count == 0 ? T("Hazır") : queue.Count == 0 ? T("Yapılacak iş yok") : F($"{queue.Count} dosya hazır") + " · " +
            (encode == 0 ? T("video yeniden kodlanmaz, hızlı sürer") : encodes.All(s => s.OnGpu) ? F($"{encode} video ekran kartıyla hızlı kodlanacak")
                : F($"{encode} video yeniden kodlanacak, uzun sürebilir"));
        _start.IsEnabled = queue.Count > 0;
    }

    private void StartProcessing()
    {
        if (_running is { IsCompleted: false }) return;
        _running = ProcessAsync();
    }

    private async Task ProcessAsync()
    {
        var queue = Queue;
        if (queue.Count == 0) { Show(T("Yapılacak iş yok."), InfoBarSeverity.Informational); return; }
        bool overwrite = _overwrite.IsOn;
        ApplyGpu();
        using var cts = _cts = new CancellationTokenSource();
        _message.IsOpen = false;
        SetBusy(true);
        int ok = 0, failed = 0;
        bool cancelled = false;
        string? lastResult = null;
        var clock = Stopwatch.StartNew();
        try
        {
            for (int index = 0; index < queue.Count; index++)
            {
                var item = queue[index];
                int position = index;
                bool active = true;
                void Report(double v)
                {
                    // Progress bildirimleri sıraya girer; dosya bittikten sonra gelen eski değer yok sayılır.
                    if (!active) return;
                    item.ShowProgress(v);
                    ShowTotal((position + v) / queue.Count, $"{item.Job.File.Name} ({position + 1}/{queue.Count})", clock.Elapsed);
                }
                try
                {
                    Report(0);
                    bool onGpu = !item.TagsOnly && JobSummary.Of(item.Job).OnGpu;
                    item.Job.WriteId3v1 = _settings.WriteId3v1;
                    lastResult = item.TagsOnly ? await WriteTagsAsync(item, position + 1, queue.Count, cts.Token)
                        : await JobRunner.RunAsync(item.Job, OutputFolder, overwrite, new Progress<double>(Report), cts.Token, NameFormat, position + 1, queue.Count);
                    active = false;
                    if (!item.TagsOnly && item.Job.Speed is { } measured) SaveSpeed(measured);
                    item.Finish("→ " + Path.GetFileName(lastResult) + (onGpu && item.Job.Gpu is null ? " · " + T("ekran kartı kodlayamadı, işlemci kullanıldı") + (item.Job.GpuProblem == "" ? "" : $" ({item.Job.GpuProblem})") : "")
                        + (!item.TagsOnly && item.Job.Speed is { } speed ? " · " + Describe.Speed(speed) : ""), true, result: lastResult);
                    ok++;
                }
                catch (OperationCanceledException) { active = false; item.Finish(T("İptal edildi"), false); cancelled = true; break; }
                catch (Exception e)
                {
                    active = false;
                    item.Finish(e.Message, false, failed: true);
                    failed++;
                }
            }
        }
        finally { _cts = null; SetBusy(false); }

        var summary = (cancelled ? T("İptal edildi.") + " " : "") + F($"{ok} dosya tamamlandı.") + (failed > 0 ? " " + F($"{failed} dosyada hata oluştu. Ayrıntı için dosyanın üzerine gel.") : "");
        UpdateTray(summary, null);
        if (!AppWindow.IsVisible) _tray.Notify(BuildInfo.Product, summary);
        Show(summary, failed > 0 ? InfoBarSeverity.Error : cancelled ? InfoBarSeverity.Warning : InfoBarSeverity.Success, lastResult);
    }

    private void ShowTotal(double fraction, string text, TimeSpan elapsed)
    {
        _progress.Value = fraction;
        // İlk saniyelerdeki tahmin yanıltıcıdır.
        var remaining = fraction > 0.03 && elapsed.TotalSeconds > 5 ? " · " + Describe.Remaining(elapsed * ((1 - fraction) / fraction)) : "";
        _queueText.Text = $"{text} · {Describe.Percent(fraction)}{remaining}";
        UpdateTray($"{text} {Describe.Percent(fraction)}", fraction);
    }

    private async Task<string> WriteTagsAsync(FileItem item, int number, int total, CancellationToken ct)
    {
        var job = item.Job;
        var path = job.File.Path;
        // Yalnızca adı değişecek dosyanın etiketlerine dokunulmaz.
        if (!item.Edited) return await RenameAsync();
        if (!AudioTagger.Supports(path)) throw new NotSupportedException(T("Bu ses biçiminde etiket yazılamıyor; bir hedef taşıyıcı seçin."));
        bool id3v1 = _settings.WriteId3v1;
        await Task.Run(() =>
        {
            if (job.KeepTags) AudioTagger.Write(path, job.Tags, id3v1, job.CleanTags, job.KeepCover);
            else AudioTagger.Clear(path);
        });
        return await RenameAsync();

        async Task<string> RenameAsync()
        {
            if (!_settings.RenameTagged || _settings.NameTemplate == OutputName.Default) return path;
            var renamed = await JobRunner.RenameAsync(job, NameFormat, number, total, ct);
            job.MovedTo(renamed);
            return renamed;
        }
    }

    private void SetBusy(bool busy)
    {
        foreach (var c in new Control[] { _addFiles, _addFolder, _remove, _recommendAll, _output, _naming, _settingsButton }) c.IsEnabled = !busy;
        _overwrite.IsEnabled = !busy && CanOverwrite;
        foreach (var page in new[] { _pageConvert, _pageTags, _pageAdvanced }) page.IsEnabled = !busy;
        _applyRecommended.IsEnabled = !busy;
        _start.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        _cancel.Visibility = _progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (!busy) UpdateQueueText();
    }

    private async Task ShowSettingsAsync()
    {
        if (_cts is not null) return;
        var acoustId = new PasswordBox { Header = T("AcoustID API anahtarı"), Password = _settings.AcoustIdKey };
        var tmdb = new PasswordBox { Header = T("TMDB API anahtarı (v3)"), Password = _settings.TmdbKey };
        var agent = new TextBox { Header = T("MusicBrainz istemci adı"), Text = _settings.UserAgent };
        string[] codes = ["", .. Available];
        var language = Choice(T("Dil"), [.. codes.Select(c => c == "" ? T("Windows'un dili") : Capital(new System.Globalization.CultureInfo(c)))]);
        language.SelectedIndex = Math.Max(0, Array.IndexOf(codes, _settings.Language));
        static string Capital(System.Globalization.CultureInfo c) => char.ToUpper(c.NativeName[0], c) + c.NativeName[1..];
        var tray = new CheckBox { Content = T("Pencere kapatılınca tepside çalışmaya devam et"), IsChecked = _settings.CloseToTray };
        var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
        foreach (var c in new UIElement[] { language, acoustId, tmdb, agent, tray, new TextBlock
            { Text = T("Bu ürün TMDB API'sini kullanır, ancak TMDB tarafından onaylanmamış veya sertifikalandırılmamıştır."), TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 } })
            panel.Children.Add(c);
        if (await Dialog(T("Ayarlar"), panel, T("Kaydet")) != ContentDialogResult.Primary) return;
        _http.DefaultRequestHeaders.UserAgent.Clear();
        if (!_http.DefaultRequestHeaders.UserAgent.TryParseAdd(agent.Text)) throw new FormatException(T("İstemci adı geçersiz. Örnek: Uygulama/1.0 (iletişim)"));
        (_settings.AcoustIdKey, _settings.TmdbKey, _settings.UserAgent) = (acoustId.Password.Trim(), tmdb.Password.Trim(), agent.Text);
        _settings.CloseToTray = tray.IsChecked == true;
        _settings.Save();
        SetLanguage(codes[language.SelectedIndex]);
    }

    private async Task<ContentDialogResult> Dialog(string title, object content, string primary, Action<ContentDialog>? setup = null)
    {
        // Uzun içerik küçük pencerede de kaydırılabilsin; liste kendi kaydırmasını yapar.
        if (content is StackPanel panel) content = new ScrollViewer { Content = panel, Padding = new Thickness(0, 0, 16, 0) };
        var dialog = new ContentDialog
        {
            Title = title, Content = content, PrimaryButtonText = primary, CloseButtonText = T("Vazgeç"),
            DefaultButton = ContentDialogButton.Primary, XamlRoot = _root.XamlRoot, RequestedTheme = _root.RequestedTheme,
        };
        setup?.Invoke(dialog);
        return await dialog.ShowAsync();
    }
}
