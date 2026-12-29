using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NebulaMediaManager.Core;

namespace NebulaMediaManager;

/// <summary>Sağdaki düzenleyici. Değişiklikler listede seçili bütün dosyalara uygulanır; ağaç ilk seçili dosyayı gösterir.</summary>
public sealed partial class MainWindow
{
    private static readonly (string Key, string Label)[] TagFields =
        [("title", "Başlık"), ("artist", "Sanatçı"), ("album", "Albüm"), ("date", "Tarih"), ("genre", "Tür"), ("track", "Parça no"), ("comment", "Açıklama")];

    private readonly Pivot _editor = new() { Margin = new Thickness(8, 0, 0, 0) };
    private readonly InfoBar _compatibility = new() { IsOpen = true, IsClosable = false };
    private readonly ComboBox _target = Combo("Hedef taşıyıcı", "MKV", "MP4", "WebM", "Opus (yalnızca ses)");
    private readonly TreeView _tree = new() { SelectionMode = TreeViewSelectionMode.Multiple, CanDragItems = false, AllowDrop = false };
    private readonly Dictionary<TreeViewNode, StreamChoice> _streamNodes = [];
    private readonly Dictionary<TreeViewNode, Action<Job, bool>> _metadataNodes = [];
    private readonly HashSet<TreeViewNode> _unsupported = [];

    private readonly StackPanel _streamPanel = new() { Spacing = 8 };
    private readonly TextBox _streamTitle = new() { Header = "Parça adı" };
    private readonly TextBox _streamLanguage = new() { Header = "Dil (tur, eng…)", Width = 160 };
    private readonly CheckBox _streamDefault = new() { Content = "Varsayılan" }, _streamForced = new() { Content = "Zorunlu" };
    private readonly TextBox _keepLanguages = new() { Header = "Tutulacak ses ve altyazı dilleri", PlaceholderText = "tur, eng" };
    private StreamChoice? _editing;

    private readonly Dictionary<string, TextBox> _tags = [];
    private readonly CheckBox _clean = new() { Content = "Diğer etiketleri temizle (reklam, encoder, istatistik)" };
    private readonly CheckBox _id3v1 = new() { Content = "MP3'e uyumluluk için ID3v1 de yaz" };

    private readonly ComboBox _mode = Combo("Kodlama", "Yalnızca taşıyıcı gerektirirse", "Önerilen durumlarda", "Her zaman");
    private readonly ComboBox _preset = Combo("Hız (preset)", "veryfast", "fast", "medium", "slow", "slower");
    private readonly ComboBox _tune = Combo("Kaynak türü (tune)", "Belirtilmedi", "Film", "Animasyon", "Grenli film");
    private readonly ComboBox _burn = Combo("Görüntüye gömülecek altyazı (libass)");
    private readonly Slider _crf = new() { Header = "Kalite (CRF, düşük = daha iyi)", Minimum = 14, Maximum = 28, StepFrequency = 1 };
    private readonly TextBlock _detected = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.7 };

    /// <summary>Denetimler koddan doldurulurken değişiklik olaylarını susturur.</summary>
    private bool _loading;

    private static ComboBox Combo(string header, params string[] items)
    {
        var box = new ComboBox { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var i in items) box.Items.Add(i);
        return box;
    }

    private static Button Button(string text, Action action)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => action();
        return b;
    }

    private static StackPanel Row(params UIElement[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in children) panel.Children.Add(c);
        return panel;
    }

    private FrameworkElement BuildEditor()
    {
        foreach (var c in new UIElement[] { _streamTitle, _streamLanguage, Row(_streamDefault, _streamForced) }) _streamPanel.Children.Add(c);
        AddPage("Akışlar", _compatibility, _target, _tree, _streamPanel, _keepLanguages, Button("Dil seçimini uygula", ApplyLanguages));

        foreach (var (key, label) in TagFields)
        {
            var box = _tags[key] = new TextBox { Header = label };
            box.TextChanged += (_, _) => Change(j => { if (box.Text == "") j.Tags.Remove(key); else j.Tags[key] = box.Text; });
        }
        AddPage("Metaveri", [.. _tags.Values, _clean, _id3v1, new TextBlock { Text = "Çevrimiçi ara", Margin = new Thickness(0, 8, 0, 0) },
            Row(Button("MusicBrainz", () => Run(() => SearchAsync(MusicBrainz))), Button("AcoustID", () => Run(() => SearchAsync((o, j) => o.SearchAcoustIdAsync(j.File)))),
                Button("TMDB", () => Run(() => SearchAsync((o, j) => o.SearchTmdbAsync(j.File.Name)))))]);
        AddPage("Encode", _mode, _crf, _preset, _tune, Button("Kaynağı tespit et", () => Run(DetectAsync)), _detected, _burn);

        _target.SelectionChanged += (_, _) => Change(j => j.Target = (Container)_target.SelectedIndex, i => i.TagsOnly = false, refresh: true);
        _mode.SelectionChanged += (_, _) => Change(j => j.Mode = (EncodeMode)_mode.SelectedIndex, refresh: true);
        _crf.ValueChanged += (_, _) => Change(j => j.Crf = (int)_crf.Value);
        _preset.SelectionChanged += (_, _) => Change(j => j.Preset = (string)_preset.SelectedItem);
        _tune.SelectionChanged += (_, _) => Change(j => j.Tune = (Tune)_tune.SelectedIndex);
        _burn.SelectionChanged += (_, _) =>
        {
            if (_loading || Selected is not [var item, ..]) return;
            var subtitle = (_burn.SelectedItem as ComboBoxItem)?.Tag as MediaStream;
            ChangeOne(item, j =>
            {
                j.BurnSubtitle = subtitle;
                // Görüntüye gömülen altyazı ayrıca taşınırsa ekranda iki kez görünür.
                foreach (var c in j.Choices.Where(c => ReferenceEquals(c.Source, subtitle))) c.Selected = false;
            });
        };
        OnCheck(_clean, v => Change(j => j.CleanTags = v));
        OnCheck(_id3v1, v => { if (_loading) return; _settings.WriteId3v1 = v; _settings.Save(); Change(_ => { }); });

        _tree.SelectionChanged += (_, _) => TreeChecked();
        _tree.ItemInvoked += (_, e) => EditStream(e.InvokedItem is TreeViewNode n ? _streamNodes.GetValueOrDefault(n) : null);
        _streamTitle.TextChanged += (_, _) => ChangeStream(s => s.Title = _streamTitle.Text);
        _streamLanguage.LostFocus += (_, _) => ChangeStream(s => s.Language = _streamLanguage.Text = Languages.Normalize(_streamLanguage.Text), refresh: true);
        OnCheck(_streamDefault, v => ChangeStream(s => s.Default = v));
        OnCheck(_streamForced, v => ChangeStream(s => s.Forced = v));
        return _editor;
    }

    private static void OnCheck(CheckBox box, Action<bool> action)
    {
        box.Checked += (_, _) => action(true);
        box.Unchecked += (_, _) => action(false);
    }

    private void AddPage(string header, params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(0, 0, 16, 16) };
        foreach (var c in children) panel.Children.Add(c);
        _editor.Items.Add(new PivotItem { Header = header, Content = new ScrollViewer { Content = panel } });
    }

    private void Change(Action<Job> action, Action<FileItem>? itemAction = null, bool refresh = false)
    {
        if (_loading) return;
        foreach (var item in Selected)
        {
            action(item.Job);
            itemAction?.Invoke(item);
            item.MarkChanged();
        }
        if (refresh) Refresh();
    }

    private void ChangeOne(FileItem item, Action<Job> action)
    {
        action(item.Job);
        item.MarkChanged();
        Refresh();
    }

    /// <summary>Bir ComboBox kendi seçim olayı sürerken yeniden doldurulursa WinUI çöker; olay bitince yenilenir.</summary>
    private void Refresh() => DispatcherQueue.TryEnqueue(LoadEditor);

    private void ChangeStream(Action<StreamChoice> action, bool refresh = false)
    {
        if (_loading || _editing is null || Selected is not [var item, ..]) return;
        action(_editing);
        item.MarkChanged();
        if (refresh) BuildTree(item);
    }

    private void LoadEditor()
    {
        _loading = true;
        try
        {
            var selected = Selected;
            _editor.Visibility = selected.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (selected.Count == 0) return;
            var item = selected[0];
            var job = item.Job;

            _compatibility.Title = item.StatusText;
            var reasons = item.Compatibility.Reasons.ToList();
            if (job.Target != Container.Mkv && job.File.Of(StreamType.Subtitle).Any(s => s.Format is "ASS" or "SSA" || s.IsImageSubtitle))
                reasons.Add("Altyazıyı birebir korumak için MKV seçin");
            if (item.Compatibility.EncodeVideo && job.Mode == EncodeMode.OnlyIfContainerRequires)
                reasons.Add("Kodlamak için: Encode sekmesi → Kodlama → Önerilen durumlarda");
            if (item.Job.File.Video is { Hdr: true }) reasons.Add("HDR: H.264'e kodlanırsa renkler soluk görünebilir");
            _compatibility.Message = string.Join("\n", reasons);
            _compatibility.Severity = item.Compatibility.Status switch
            {
                CompatibilityStatus.Approved => InfoBarSeverity.Success,
                CompatibilityStatus.FixWithoutEncoding => InfoBarSeverity.Informational,
                CompatibilityStatus.Partial => InfoBarSeverity.Warning,
                _ => InfoBarSeverity.Error,
            };
            _target.SelectedIndex = item.TagsOnly ? -1 : (int)job.Target;
            _target.PlaceholderText = "Yalnızca etiketleri güncelle (yerinde)";

            foreach (var (key, box) in _tags)
            {
                var values = selected.Select(i => i.Job.Tags.GetValueOrDefault(key, "")).Distinct().ToList();
                box.Text = values.Count == 1 ? values[0] : "";
                box.PlaceholderText = values.Count == 1 ? "" : "(farklı değerler; yazarsanız hepsine uygulanır)";
            }
            _clean.IsChecked = job.CleanTags;
            _id3v1.IsChecked = _settings.WriteId3v1;

            _mode.SelectedIndex = (int)job.Mode;
            _crf.Value = job.Crf;
            _preset.SelectedItem = job.Preset;
            _tune.SelectedIndex = (int)job.Tune;
            _detected.Text = "";
            _burn.Items.Clear();
            _burn.Items.Add(new ComboBoxItem { Content = "Yok" });
            _burn.SelectedIndex = 0;
            foreach (var s in job.File.Of(StreamType.Subtitle).Where(s => !s.IsImageSubtitle))
            {
                _burn.Items.Add(new ComboBoxItem { Content = Describe(s, s.Language), Tag = s });
                if (ReferenceEquals(job.BurnSubtitle, s)) _burn.SelectedIndex = _burn.Items.Count - 1;
            }
            BuildTree(item);
            EditStream(_editing is not null && job.Choices.Contains(_editing) ? _editing : null);
        }
        finally { _loading = false; }
    }

    private void BuildTree(FileItem item)
    {
        bool outer = _loading;
        _loading = true;
        var job = item.Job;
        _tree.SelectedNodes.Clear();
        _tree.RootNodes.Clear();
        _streamNodes.Clear();
        _metadataNodes.Clear();
        _unsupported.Clear();
        var check = new List<TreeViewNode>();

        foreach (var (type, label) in new[] { (StreamType.Video, "Video"), (StreamType.Audio, "Sesler"), (StreamType.Subtitle, "Altyazılar") })
        {
            var choices = job.Choices.Where(c => c.Source.Type == type).ToList();
            if (choices.Count == 0) continue;
            var parent = new TreeViewNode { Content = label, IsExpanded = true };
            bool opusTaken = false;
            foreach (var choice in choices)
            {
                var plan = ContainerRules.Plan(choice.Source, job, item.Compatibility);
                bool unsupported = !item.TagsOnly && plan.Action == StreamAction.Unsupported;
                var note = item.TagsOnly ? "dokunulmaz" : plan.Note;
                if (!item.TagsOnly && job.Target == Container.Opus && type == StreamType.Audio && choice.Selected)
                {
                    if (opusTaken) note = "Opus tek ses taşır, atlanır";
                    opusTaken = true;
                }
                var node = new TreeViewNode { Content = $"{Describe(choice.Source, choice.Language)}  →  {note}" };
                parent.Children.Add(node);
                _streamNodes[node] = choice;
                if (unsupported) _unsupported.Add(node);
                else if (choice.Selected) check.Add(node);
            }
            _tree.RootNodes.Add(parent);
        }

        var metadata = new TreeViewNode { Content = "Metaveri", IsExpanded = true };
        AddMetadata("Etiketler", job.KeepTags, (j, v) => j.KeepTags = v);
        if (job.File.HasChapters) AddMetadata("Bölümler", job.KeepChapters, (j, v) => j.KeepChapters = v);
        if (job.File.CoverIndex >= 0) AddMetadata("Kapak resmi", job.KeepCover, (j, v) => j.KeepCover = v);
        if (job.File.AttachmentCount > 0) AddMetadata($"Yazı tipleri ve ekler ({job.File.AttachmentCount}, yalnızca MKV)", job.KeepAttachments, (j, v) => j.KeepAttachments = v);
        _tree.RootNodes.Add(metadata);
        foreach (var n in check) _tree.SelectedNodes.Add(n);
        _loading = outer;

        void AddMetadata(string label, bool on, Action<Job, bool> set)
        {
            var node = new TreeViewNode { Content = label };
            metadata.Children.Add(node);
            _metadataNodes[node] = set;
            if (on) check.Add(node);
        }
    }

    private void TreeChecked()
    {
        if (_loading || Selected is not [var item, ..]) return;
        var on = _tree.SelectedNodes.ToHashSet();
        foreach (var (node, choice) in _streamNodes)
            if (!_unsupported.Contains(node)) choice.Selected = on.Contains(node);
        foreach (var (node, set) in _metadataNodes) set(item.Job, on.Contains(node));
        item.MarkChanged();
    }

    private void EditStream(StreamChoice? choice)
    {
        bool outer = _loading;
        _loading = true;
        _editing = choice;
        _streamPanel.Visibility = choice is null ? Visibility.Collapsed : Visibility.Visible;
        if (choice is not null)
        {
            _streamTitle.Text = choice.Title;
            _streamLanguage.Text = choice.Language;
            _streamDefault.IsChecked = choice.Default;
            _streamForced.IsChecked = choice.Forced;
        }
        _loading = outer;
    }

    private static string Describe(MediaStream s, string language)
    {
        var parts = new List<string>();
        if (language != "") parts.Add(CultureInfo.GetCultureInfo(language).DisplayName);
        parts.Add(s.Format switch { "AVC" => "H.264", "HEVC" => "H.265", "SubRip" => "SRT", _ => s.Format });
        if (s.Type == StreamType.Video)
        {
            if (s.Profile != "") parts.Add(s.Level > 0 ? $"{s.Profile}@{s.Level.ToString("0.0", CultureInfo.InvariantCulture)}" : s.Profile);
            parts.Add($"{s.Width}x{s.Height}");
        }
        if (s.Type == StreamType.Audio) parts.Add(s.Channels switch { 1 => "mono", 2 => "stereo", 6 => "5.1", 8 => "7.1", var n => $"{n} kanal" });
        if (s.Forced) parts.Add("zorunlu");
        if (s.Title != "") parts.Add($"“{s.Title}”");
        if (s.ExternalPath is not null) parts.Add($"({Path.GetFileName(s.ExternalPath)})");
        return string.Join(" ", parts);
    }

    /// <summary>Dili bilinmeyen akışlar yanlışlıkla silinmesin diye tutulur.</summary>
    private void ApplyLanguages()
    {
        var keep = _keepLanguages.Text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Select(Languages.Normalize).Where(l => l != "").ToHashSet();
        if (keep.Count == 0) { Show("En az bir geçerli dil yazın, örneğin: tur, eng", InfoBarSeverity.Warning); return; }
        Change(job =>
        {
            foreach (var type in new[] { StreamType.Audio, StreamType.Subtitle })
            {
                var choices = job.Choices.Where(c => c.Source.Type == type).ToList();
                bool any = choices.Any(c => c.Language == "" || keep.Contains(c.Language));
                // Hiçbiri eşleşmezse dosya sessiz kalmasın diye sesler olduğu gibi bırakılır.
                if (type == StreamType.Audio && !any) continue;
                foreach (var c in choices) c.Selected = c.Language == "" || keep.Contains(c.Language);
            }
        }, refresh: true);
    }

    private async Task DetectAsync()
    {
        _detected.Text = "Örnek kareler inceleniyor…";
        SourceGuess? first = null;
        var selected = Selected;
        foreach (var item in selected.Where(i => i.Job.File.Video is not null))
        {
            var guess = await SourceDetector.DetectAsync(item.Job.File);
            item.Job.Tune = guess.Tune;
            item.MarkChanged();
            first ??= guess;
        }
        LoadEditor();
        _detected.Text = first is null ? "Video yok." : $"Tahmin: {first.Reason}. Gerekirse yukarıdan değiştirin.";
    }

    private static Task<List<MetadataMatch>> MusicBrainz(OnlineMetadata online, Job job)
    {
        var title = job.Tags.GetValueOrDefault("title", "");
        var artist = job.Tags.GetValueOrDefault("artist", "");
        if (title == "")
        {
            // "Sanatçı - Parça" dosya adı
            var parts = Path.GetFileNameWithoutExtension(job.File.Path).Split(" - ", 2);
            (artist, title) = parts.Length == 2 ? (parts[0], parts[1]) : (artist, parts[0]);
        }
        return online.SearchMusicBrainzAsync(title, artist);
    }

    private async Task SearchAsync(Func<OnlineMetadata, Job, Task<List<MetadataMatch>>> search)
    {
        if (Selected is not [var item, ..]) return;
        var matches = await search(new OnlineMetadata(_http, _settings), item.Job);
        if (matches.Count == 0) { Show("Eşleşme bulunamadı.", InfoBarSeverity.Informational); return; }
        var list = new ListView { MaxHeight = 400 };
        foreach (var m in matches) list.Items.Add(m.ToString());
        list.SelectedIndex = 0;
        if (await Dialog(item.Job.File.Name, list, "Alanlara aktar") != ContentDialogResult.Primary || list.SelectedIndex < 0) return;
        // Yalnızca alanlar dolar; dosyaya "İşle" ile yazılır.
        ChangeOne(item, job => { foreach (var (k, v) in matches[list.SelectedIndex].Tags) job.Tags[k] = v; });
    }
}
