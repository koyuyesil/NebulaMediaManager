using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using NebulaMediaManager.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace NebulaMediaManager;

/// <summary>Dosya listesi, komutlar ve kuyruk. Sağdaki düzenleyici MainWindow.Editor.cs içindedir.</summary>
public sealed partial class MainWindow : Window
{
    private static readonly string[] Extensions =
        [".mkv", ".mp4", ".m4v", ".mov", ".webm", ".avi", ".ts", ".m2ts", ".wmv", ".mpg", ".opus", ".mp3", ".m4a", ".ogg", ".flac", ".mka"];

    private readonly Settings _settings = Settings.Load();
    private readonly HttpClient _http;
    private readonly ListView _files = new() { SelectionMode = ListViewSelectionMode.Extended };
    private readonly InfoBar _message = new() { IsOpen = false };
    private readonly CheckBox _overwrite = new() { Content = "Kaynağın üzerine yaz" };
    private readonly TextBlock _empty = new()
    {
        Text = "Dosyaları buraya sürükleyin\nveya Dosya ekle'ye dokunun", TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6,
    };
    private readonly AppBarButton _start, _cancel, _remove;
    private readonly Grid _root = new() { AllowDrop = true };
    private CancellationTokenSource? _cts;
    private Task? _running;
    private string? _outputFolder;

    private List<FileItem> Items => _files.Items.Cast<Grid>().Select(g => (FileItem)g.Tag).ToList();
    private List<FileItem> Selected => _files.SelectedItems.Cast<Grid>().Select(g => (FileItem)g.Tag).ToList();

    public MainWindow(string[] startupFiles)
    {
        _http = OnlineMetadata.CreateHttpClient(_settings);
        Title = "Nebula Media Manager";
        SystemBackdrop = new MicaBackdrop();

        _start = Command("İşle", Symbol.Play, StartProcessing);
        _cancel = Command("İptal", Symbol.Cancel, () => _cts?.Cancel());
        _remove = Command("Kaldır", Symbol.Remove, RemoveSelected);
        _cancel.IsEnabled = false;
        var bar = new CommandBar { DefaultLabelPosition = CommandBarDefaultLabelPosition.Right, Background = null, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var c in new ICommandBarElement[]
        {
            Command("Dosya ekle", Symbol.OpenFile, () => Run(PickFilesAsync)), Command("Klasör ekle", Symbol.Folder, () => Run(PickFolderAsync)),
            _remove, new AppBarSeparator(), _start, _cancel, new AppBarSeparator(),
            Command("Çıktı klasörü", Symbol.MoveToFolder, () => Run(PickOutputAsync)), BuildThemeButton(), Command("Ayarlar", Symbol.Setting, () => Run(ShowSettingsAsync)),
        }) bar.PrimaryCommands.Add(c);

        _root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        _root.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star), MinWidth = 260 });
        _root.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
        Place(bar, 0, 0, 2);
        Place(_files, 1, 0);
        Place(_empty, 1, 0);
        Place(BuildEditor(), 1, 1);
        var bottom = new StackPanel { Margin = new Thickness(12, 4, 12, 8) };
        bottom.Children.Add(_overwrite);
        bottom.Children.Add(_message);
        Place(bottom, 2, 0, 2);
        Content = _root;

        _files.SelectionChanged += (_, _) => LoadEditor();
        _root.DragOver += (_, e) => e.AcceptedOperation = DataPackageOperation.Copy;
        _root.Drop += (_, e) => Run(async () =>
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            var items = await e.DataView.GetStorageItemsAsync();
            await AddAsync(items.SelectMany(i => i is StorageFolder f ? MediaIn(f.Path) : new[] { i.Path }));
        });
        InitializeShell();
        LoadEditor();
        if (startupFiles.Length > 0) Run(() => AddAsync(startupFiles));
    }

    private void Place(FrameworkElement element, int row, int column, int span = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, span);
        _root.Children.Add(element);
    }

    private static AppBarButton Command(string label, Symbol symbol, Action action)
    {
        var button = new AppBarButton { Label = label, Icon = new SymbolIcon(symbol) };
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Olay işleyicilerindeki hataları yutmak yerine gösterir.</summary>
    private async void Run(Func<Task> action)
    {
        try { await action(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { Show(e.Message, InfoBarSeverity.Error); }
    }

    private void Show(string text, InfoBarSeverity severity)
    {
        _message.Message = text;
        _message.Severity = severity;
        _message.IsOpen = true;
    }

    private async Task PickFilesAsync()
    {
        var picker = new FileOpenPicker(AppWindow.Id);
        foreach (var e in Extensions) picker.FileTypeFilter.Add(e);
        await AddAsync((await picker.PickMultipleFilesAsync()).Select(f => f.Path));
    }

    private async Task PickFolderAsync()
    {
        if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is { } folder) await AddAsync(MediaIn(folder.Path));
    }

    private async Task PickOutputAsync()
    {
        _outputFolder = (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync())?.Path;
        Show(_outputFolder is null ? "Çıktı, kaynak dosyanın yanına yazılacak." : $"Çıktı klasörü: {_outputFolder}", InfoBarSeverity.Informational);
    }

    private static IEnumerable<string> MediaIn(string folder) => Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).Order();

    private async Task AddAsync(IEnumerable<string> paths)
    {
        var errors = new List<string>();
        foreach (var path in paths.ToList())
        {
            if (Items.Any(i => i.Job.File.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;
            try
            {
                var item = new FileItem(await MediaAnalyzer.AnalyzeAsync(path));
                _files.Items.Add(item.View);
                _empty.Visibility = Visibility.Collapsed;
                if (_files.SelectedItems.Count == 0) _files.SelectedItems.Add(item.View);
            }
            catch (Exception e) { errors.Add($"{Path.GetFileName(path)}: {e.Message}"); }
        }
        if (errors.Count > 0) Show(string.Join('\n', errors), InfoBarSeverity.Warning);
    }

    private void RemoveSelected()
    {
        foreach (var item in Selected) _files.Items.Remove(item.View);
        _empty.Visibility = _files.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void StartProcessing()
    {
        if (_running is { IsCompleted: false }) return;
        _running = ProcessAsync();
    }

    private async Task ProcessAsync()
    {
        var queue = Items.Where(i => !i.Done).ToList();
        if (queue.Count == 0) { Show("İşlenecek dosya yok.", InfoBarSeverity.Informational); return; }
        bool overwrite = _overwrite.IsChecked == true;
        using var cts = _cts = new CancellationTokenSource();
        SetBusy(true);
        int ok = 0, failed = 0, skipped = 0;
        try
        {
            int index = 0;
            foreach (var item in queue)
            {
                int position = index++;
                UpdateTray($"{item.Job.File.Name} ({position + 1}/{queue.Count})", (double)position / queue.Count);
                if (item.NothingToDo) { item.Finish("Değişiklik yok, atlandı", false); skipped++; continue; }
                try
                {
                    item.ShowProgress(0);
                    var result = item.TagsOnly ? await WriteTagsAsync(item)
                        : await JobRunner.RunAsync(item.Job, _outputFolder, overwrite, new Progress<double>(v =>
                        {
                            if (_cts != cts || item.Done) return;
                            item.ShowProgress(v);
                            UpdateTray($"{item.Job.File.Name} ({position + 1}/{queue.Count}) %{v * 100:0}", (position + v) / queue.Count);
                        }), cts.Token);
                    item.Finish($"Tamamlandı → {Path.GetFileName(result)}", true);
                    ok++;
                }
                catch (OperationCanceledException) { item.Finish("İptal edildi", false); break; }
                catch (Exception e)
                {
                    item.Finish("Hata: " + e.Message, false);
                    Show($"{item.Job.File.Name}: {e.Message}", InfoBarSeverity.Error);
                    failed++;
                }
            }
        }
        finally { _cts = null; SetBusy(false); }
        var summary = $"{ok} dosya tamamlandı" + (failed > 0 ? $", {failed} hata" : "");
        UpdateTray(summary, null);
        if (!AppWindow.IsVisible) _tray.Notify(Title, summary);
        if (failed == 0) Show($"{ok}/{queue.Count - skipped} dosya tamamlandı" + (skipped > 0 ? $", {skipped} dosyada değişiklik gerekmedi." : "."), ok == queue.Count - skipped ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private async Task<string> WriteTagsAsync(FileItem item)
    {
        var job = item.Job;
        var path = job.File.Path;
        if (!AudioTagger.Supports(path)) throw new NotSupportedException("Bu ses biçiminde etiket yazılamıyor; bir hedef taşıyıcı seçin.");
        bool id3v1 = _settings.WriteId3v1;
        await Task.Run(() =>
        {
            if (job.KeepTags) AudioTagger.Write(path, job.Tags, id3v1, job.CleanTags, job.KeepCover);
            else AudioTagger.Clear(path);
        });
        return path;
    }

    private void SetBusy(bool busy)
    {
        _start.IsEnabled = _remove.IsEnabled = _editor.IsEnabled = !busy;
        _cancel.IsEnabled = busy;
    }

    private async Task ShowSettingsAsync()
    {
        var acoustId = new PasswordBox { Header = "AcoustID API anahtarı", Password = _settings.AcoustIdKey };
        var tmdb = new PasswordBox { Header = "TMDB API anahtarı (v3)", Password = _settings.TmdbKey };
        var agent = new TextBox { Header = "MusicBrainz istemci adı", Text = _settings.UserAgent };
        var tray = new CheckBox { Content = "Pencere kapatılınca tepside çalışmaya devam et", IsChecked = _settings.CloseToTray };
        var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
        foreach (var c in new UIElement[] { acoustId, tmdb, agent, tray, new TextBlock
            { Text = "Bu ürün TMDB API'sini kullanır, ancak TMDB tarafından onaylanmamış veya sertifikalandırılmamıştır.", TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 } })
            panel.Children.Add(c);
        if (await Dialog("Ayarlar", panel, "Kaydet") != ContentDialogResult.Primary) return;
        _http.DefaultRequestHeaders.UserAgent.Clear();
        if (!_http.DefaultRequestHeaders.UserAgent.TryParseAdd(agent.Text)) throw new FormatException("İstemci adı geçersiz. Örnek: Uygulama/1.0 (iletişim)");
        (_settings.AcoustIdKey, _settings.TmdbKey, _settings.UserAgent) = (acoustId.Password.Trim(), tmdb.Password.Trim(), agent.Text);
        _settings.CloseToTray = tray.IsChecked == true;
        _settings.Save();
    }

    private async Task<ContentDialogResult> Dialog(string title, object content, string primary) => await new ContentDialog
    {
        Title = title, Content = content, PrimaryButtonText = primary, CloseButtonText = "Vazgeç",
        DefaultButton = ContentDialogButton.Primary, XamlRoot = _root.XamlRoot, RequestedTheme = _root.RequestedTheme,
    }.ShowAsync();
}
