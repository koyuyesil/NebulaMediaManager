using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Sağdaki düzenleyici. Hedef, dil ve etiket değişiklikleri seçili bütün dosyalara uygulanır.</summary>
public sealed partial class MainWindow
{
    private static readonly Profile[] VideoProfiles = [Profile.QuickFix, Profile.PlayAnywhere, Profile.Archive, Profile.Web, Profile.AudioOnly];
    private static readonly Profile[] AudioProfiles = [Profile.TagsOnly, Profile.AudioOnly, Profile.Archive];

    private static readonly Container[] AudioContainers = [Container.M4a, Container.Mp3, Container.Opus];
    private static readonly int[] AudioRates = [0, 96, 128, 160, 192, 256, 320];
    private static string[] PresetNames => [T("En hızlı (daha büyük dosya)"), T("Hızlı"), T("Dengeli (önerilen)"), T("Yavaş"), T("En yavaş (daha küçük dosya)")];

    /// <summary>Hız listesiyle aynı sırada x264 adları.</summary>
    private static readonly string[] Presets = ["veryfast", "fast", "medium", "slow", "slower"];

    /// <summary>Etiket adı → metin kutusu.</summary>
    private Dictionary<string, TextBox> _tags = null!;
    private readonly Dictionary<string, string> _loadedTags = [];
    /// <summary>Denetimler koddan doldurulurken değişiklik olaylarını susturur.</summary>
    private bool _loading;
    private FileItem? _shown;

    private void ConnectEditor()
    {
        _tags = new()
        {
            ["title"] = _tagTitle, ["artist"] = _tagArtist, ["album"] = _tagAlbum, ["date"] = _tagDate,
            ["genre"] = _tagGenre, ["track"] = _tagTrack, ["comment"] = _tagComment,
        };
        foreach (var (key, box) in _tags)
            box.TextChanged += (_, _) =>
            {
                // WinUI bu olayı gecikmeli gönderir; koddan yazılan metin de _loading kapandıktan sonra buraya düşer.
                // Karşılaştırma olmazsa yalnızca dosya seçmek etiketleri değiştirir, çoklu seçimde siler.
                if (box.Text == _loadedTags.GetValueOrDefault(key, "")) return;
                _loadedTags[key] = box.Text;
                Change(i => { if (box.Text == "") i.Job.Tags.Remove(key); else i.Job.Tags[key] = box.Text; });
            };

        _tabs.SelectionChanged += (_, _) => ShowPage();
        _tabs.SelectedItem = _tabConvert;
        _applyRecommended.Click += (_, _) => { foreach (var i in Selected) if (i.Recommended is { } p) i.Apply(p); Refresh(); };
        _applyLanguages.Click += (_, _) => ApplyLanguages();
        _detect.Click += (_, _) => Run(DetectAsync);
        _reset.Click += (_, _) => { foreach (var i in Selected) i.Reset(); Refresh(); };
        _musicBrainz.Click += (_, _) => Run(() => SearchAsync(MusicBrainz));
        _acoustId.Click += (_, _) => Run(() => SearchAsync((o, j) => o.SearchAcoustIdAsync(j.File)));
        _tmdb.Click += (_, _) => Run(() => SearchAsync((o, j) => o.SearchTmdbAsync(j.File.Name)));

        _target.SelectionChanged += (_, _) => Change(i =>
        {
            if (i.TagsOnly) i.Apply(Profile.AudioOnly);
            i.Job.ClearCustom();
            i.Job.Target = (Container)_target.SelectedIndex;
        }, refresh: true);
        _audioFormat.SelectionChanged += (_, _) => ChangeAudio(j => j.Target = AudioContainers[_audioFormat.SelectedIndex]);
        _audioRate.SelectionChanged += (_, _) => ChangeAudio(j => j.AudioKbps = AudioRates[_audioRate.SelectedIndex]);
        _editFormat.Click += (_, _) => { if (CurrentFormat is { } f) Run(() => EditFormatAsync(f)); };
        _deleteFormat.Click += (_, _) => { if (CurrentFormat is { } f) Run(() => DeleteFormatAsync(f)); };
        _mode.SelectionChanged += (_, _) => ChangeVideo(j => j.Mode = (EncodeMode)_mode.SelectedIndex, refresh: true);
        _crf.ValueChanged += (_, _) => { ShowQuality(); ChangeVideo(j => j.Crf = (int)_crf.Value); };
        _preset.SelectionChanged += (_, _) => ChangeVideo(j => j.Preset = Presets[_preset.SelectedIndex]);
        _tune.SelectionChanged += (_, _) => ChangeVideo(j => j.Tune = (Tune)_tune.SelectedIndex);
        _burn.SelectionChanged += (_, _) =>
        {
            if (_loading || _shown is not { } item) return;
            item.Burn((_burn.SelectedItem as ComboBoxItem)?.Tag as MediaStream);
            Refresh();
        };
        _encodeOn.SelectionChanged += (_, _) => ChangeEncodeOn();
        _gpuRetry.Click += (_, _) => Run(DetectGpuAsync);
        _gpuCopy.Click += (_, _) => CopyGpuReport();
        _speedReport.Click += (_, _) => Run(ShowSpeedReportAsync);
        OnCheck(_clean, v => Change(i => i.Job.CleanTags = v));
        OnCheck(_id3v1, v => { if (_loading) return; _settings.WriteId3v1 = v; _settings.Save(); Change(_ => { }); });
        _tree.Changed += () => { _shown?.MarkChanged(); Refresh(); };
    }

    private void ChangeAudio(Action<Job> action)
    {
        if (_loading) return;
        foreach (var i in Selected.Where(i => i.Profile == Profile.AudioOnly)) { action(i.Job); i.MarkChanged(); }
        Refresh();
    }

    /// <summary>Seçili dosyaların tümünde uygulanmış, kayıtlı özel biçim.</summary>
    private CustomFormat? CurrentFormat => Selected is { Count: > 0 } s && s.All(i => i.Job.CustomName == s[0].Job.CustomName)
        ? _settings.CustomFormats.FirstOrDefault(f => f.Name == s[0].Job.CustomName) : null;

    private static void OnCheck(CheckBox box, Action<bool> action)
    {
        box.Checked += (_, _) => action(true);
        box.Unchecked += (_, _) => action(false);
    }

    private void ShowPage()
    {
        _pageConvert.Visibility = _tabs.SelectedItem == _tabConvert ? Visibility.Visible : Visibility.Collapsed;
        _pageTags.Visibility = _tabs.SelectedItem == _tabTags ? Visibility.Visible : Visibility.Collapsed;
        _pageAdvanced.Visibility = _tabs.SelectedItem == _tabAdvanced ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Change(Action<FileItem> action, bool refresh = false)
    {
        if (_loading) return;
        foreach (var item in Selected)
        {
            action(item);
            item.MarkChanged();
        }
        if (refresh) Refresh();
    }

    /// <summary>Video ayarları ses dosyalarını "değiştirildi" saymasın.</summary>
    private void ChangeVideo(Action<Job> action, bool refresh = false)
    {
        if (_loading) return;
        foreach (var item in Selected.Where(i => i.Job.File.Video is not null))
        {
            action(item.Job);
            item.MarkChanged();
        }
        if (refresh) Refresh();
    }

    /// <summary>Bir denetim kendi olayı sürerken yeniden doldurulursa WinUI çöker; olay bitince yenilenir.</summary>
    private void Refresh() => DispatcherQueue.TryEnqueue(LoadEditor);

    private void LoadEditor()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var selected = Selected;
            _editor.Visibility = selected.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (selected.Count == 0) { _shown = null; return; }
            var item = selected[0];
            bool many = selected.Count > 1;
            // Ses dosyasında ilk iş genellikle etikettir.
            if (item != _shown && !many && _tabs.SelectedItem != _tabAdvanced) _tabs.SelectedItem = item.TagsOnly ? _tabTags : _tabConvert;
            _shown = item;
            LoadHeader(selected);
            LoadConvertPage(selected);
            LoadTagsPage(selected);
            LoadAdvancedPage(item, many);
            ShowPage();
        }
        finally { _loading = false; }
    }

    private void LoadHeader(List<FileItem> selected)
    {
        var item = selected[0];
        bool many = selected.Count > 1;
        _title.Text = many ? F($"{selected.Count} dosya seçili") : item.Job.File.Name;
        _subtitle.Text = many ? "" : Describe.File(item.Job.File);
        _subtitle.Visibility = _compatibility.Visibility = many ? Visibility.Collapsed : Visibility.Visible;
        _badges.Children.Clear();
        if (!many) foreach (var b in Ui.Badges(item.Compatibility)) _badges.Children.Add(b);
        _badges.Visibility = _badges.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _compatibility.Title = item.StatusText;
        var reasons = item.Compatibility.Reasons.ToList();
        if (item.Compatibility.Status == CompatibilityStatus.Universal) reasons.Add(T("Yaygın oynatıcılarda sorunsuz çalışması beklenir."));
        if (item.Job.File.Video is { Hdr: true }) reasons.Add(T("HDR: H.264'e kodlanırsa renkler soluk görünebilir"));
        _compatibility.Message = string.Join(" · ", reasons);
        _compatibility.Severity = item.Compatibility.Status switch
        {
            CompatibilityStatus.Universal => InfoBarSeverity.Success,
            CompatibilityStatus.FixWithoutEncoding => InfoBarSeverity.Informational,
            CompatibilityStatus.Partial => InfoBarSeverity.Warning,
            _ => InfoBarSeverity.Error,
        };
        _compatibility.ActionButton = item.Recommended is { } p && p != item.Profile ? _applyRecommended : null;
    }

    private void LoadConvertPage(List<FileItem> selected)
    {
        var item = selected[0];
        bool many = selected.Count > 1;
        var options = selected.All(i => i.Job.File.Video is null) ? AudioProfiles : VideoProfiles;
        _profiles.Children.Clear();
        foreach (var p in options)
            _profiles.Children.Add(ProfileButton(p, selected.All(i => i.Profile == p), !many && item.Recommended == p));

        var current = CurrentFormat;
        bool allAudio = selected.All(i => i.Job.File.Video is null);
        foreach (var f in _settings.CustomFormats.Where(f => !allAudio || f.Target.IsAudio()))
        {
            var card = Card(f.Name, Describe.Custom(f), "\uE9E9", Palette.Slate, f == current, false);
            card.Click += (_, _) => ApplyFormat(f);
            _profiles.Children.Add(card);
        }
        var add = Card(T("Özel biçim ekle"), T("Dosya türü, video, ses ve boyutu sen seç"), "\uE710", Palette.Slate, false, false);
        add.Click += (_, _) => { add.IsChecked = false; Run(() => EditFormatAsync(null)); };
        _profiles.Children.Add(add);
        _customBar.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;

        bool audioOutput = selected.All(i => i.Profile == Profile.AudioOnly);
        _audioCard.Visibility = audioOutput ? Visibility.Visible : Visibility.Collapsed;
        if (audioOutput)
        {
            _audioFormat.SelectedIndex = selected.All(i => i.Job.Target == item.Job.Target) ? Array.IndexOf(AudioContainers, item.Job.Target) : -1;
            _audioRate.SelectedIndex = selected.All(i => i.Job.AudioKbps == item.Job.AudioKbps) ? Array.IndexOf(AudioRates, item.Job.AudioKbps) : -1;
        }

        var summary = item.TagsOnly ? T("Yalnızca etiketler değişir; sese dokunulmaz.") : JobSummary.Of(item.Job).ToString();
        if (!item.TagsOnly && item.Job.Target != Container.Mkv && !item.Job.Target.IsAudio() && item.Job.File.Of(StreamType.Subtitle).Any(s => s.Format is "ASS" or "SSA" || s.IsImageSubtitle))
            summary += "\n" + T("Altyazıları birebir korumak için Arşivle'yi seç.");
        _summary.Text = summary;
        _summary.Visibility = _tree.Visibility = many ? Visibility.Collapsed : Visibility.Visible;
        _multiNote.Visibility = many ? Visibility.Visible : Visibility.Collapsed;
        if (!many) _tree.Load(item);

        var languages = selected.Where(i => !i.TagsOnly).SelectMany(i => i.Job.Choices)
            .Where(c => c.Source.Type != StreamType.Video && c.Language != "").Select(c => c.Language).Distinct().OrderBy(Describe.Language).ToList();
        _languageCard.Visibility = languages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        _languages.Children.Clear();
        foreach (var code in languages)
        {
            bool on = selected.Any(i => i.Job.Choices.Any(c => c.Language == code && c.Selected));
            _languages.Children.Add(new CheckBox { Content = Describe.Language(code), Tag = code, IsChecked = on });
        }
    }

    private ToggleButton ProfileButton(Profile profile, bool on, bool recommended)
    {
        var (title, detail, glyph, color) = Describe.Profile(profile);
        var button = Card(title, detail, glyph, color, on, recommended);
        button.Click += (_, _) =>
        {
            // Karışık seçimde video hedefleri ses dosyalarına uygulanmaz.
            foreach (var i in Selected) if (i.Job.File.Video is not null || AudioProfiles.Contains(profile)) i.Apply(profile);
            Refresh();
        };
        return button;
    }

    private static ToggleButton Card(string title, string detail, string glyph, Windows.UI.Color color, bool on, bool recommended)
    {
        var top = Ui.Row(Ui.Tile(glyph, color));
        if (recommended) top.Children.Add(Ui.Chip(T("Önerilen"), Tone.Success));
        // Seçili düğmenin zemini vurgu rengi olduğundan yazılar rengini düğmeden alır.
        var button = new ToggleButton
        {
            IsChecked = on, Width = 134, Height = 124,
            HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(12),
            Content = Ui.Column(4, top, new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = detail, FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.85 }),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, $"{title}. {detail}");
        return button;
    }

    private void LoadTagsPage(List<FileItem> selected)
    {
        foreach (var (key, box) in _tags)
        {
            var values = selected.Select(i => i.Job.Tags.GetValueOrDefault(key, "")).Distinct().ToList();
            var text = values.Count == 1 ? values[0] : "";
            _loadedTags[key] = text;
            if (box.Text != text) box.Text = text;
            box.PlaceholderText = values.Count == 1 ? "" : T("Farklı değerler; yazarsan hepsi değişir");
        }
        _clean.IsChecked = selected[0].Job.CleanTags;
        _id3v1.IsChecked = _settings.WriteId3v1;
        _id3v1.Visibility = selected.Any(i => i.Job.File.Path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) ? Visibility.Visible : Visibility.Collapsed;
        bool video = selected[0].Job.File.Video is not null;
        _tmdb.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        _musicBrainz.Visibility = _acoustId.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        // Arama tek dosya içindir; sonucu birden çok dosyaya yazmak yanlış olur.
        _tmdb.IsEnabled = _musicBrainz.IsEnabled = _acoustId.IsEnabled = selected.Count == 1;
    }

    private void LoadAdvancedPage(FileItem item, bool many)
    {
        var job = item.Job;
        _target.SelectedIndex = item.TagsOnly ? -1 : (int)job.Target;
        _target.PlaceholderText = T("Yalnızca etiketler (yerinde)");
        _mode.SelectedIndex = (int)job.Mode;
        _crf.Value = job.Crf;
        ShowQuality();
        _preset.SelectedIndex = Array.IndexOf(Presets, job.Preset);
        _tune.SelectedIndex = (int)job.Tune;
        // Film/animasyon ayarını yalnızca işlemci kodlayıcıları bilir.
        _tune.IsEnabled = item.TagsOnly || !JobSummary.Of(job).OnGpu;
        _detect.IsEnabled = item.Job.File.Video is not null && _tune.IsEnabled;
        ShowGpu();
        if (!_detecting) _detected.Text = "";
        _detected.Visibility = _detected.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        _burn.IsEnabled = !many;
        List<(string, object?)> subtitles = [(T("Yok"), null), .. job.File.Of(StreamType.Subtitle).Where(s => !s.IsImageSubtitle)
            .Select(s => ($"{Describe.Language(s.Language)} · {Describe.Stream(s)}", (object?)s))];
        FillChoices(_burn, subtitles, subtitles.FindIndex(s => ReferenceEquals(s.Item2, job.BurnSubtitle)));
    }

    /// <summary>
    /// Öğeleri yalnızca gerçekten değiştiyse yeniler. Seçim yapılınca liste kapanırken öğeleri silinirse
    /// WinUI uygulamayı çökertir; olayı ertelemek bunu önlemeye yetmez.
    /// </summary>
    private static void FillChoices(ComboBox box, List<(string Text, object? Tag)> choices, int selected)
    {
        var current = box.Items.Cast<ComboBoxItem>().Select(i => ((string)i.Content, (object?)i.Tag));
        if (!current.SequenceEqual(choices))
        {
            box.Items.Clear();
            foreach (var (text, tag) in choices) box.Items.Add(new ComboBoxItem { Content = text, Tag = tag });
        }
        if (box.SelectedIndex != selected) box.SelectedIndex = selected;
    }

    private void ShowQuality() => _crfText.Text = Describe.Quality((int)_crf.Value);

    /// <summary>Dili bilinmeyen akışlar yanlışlıkla silinmesin diye tutulur.</summary>
    private void ApplyLanguages()
    {
        var keep = _languages.Children.Cast<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToHashSet();
        int untouched = 0;
        Change(item =>
        {
            foreach (var type in new[] { StreamType.Audio, StreamType.Subtitle })
            {
                var choices = item.Job.Choices.Where(c => c.Source.Type == type).ToList();
                bool any = choices.Any(c => c.Language == "" || keep.Contains(c.Language));
                // Hiçbiri eşleşmezse dosya sessiz kalmasın diye sesler olduğu gibi bırakılır.
                if (type == StreamType.Audio && !any) { if (choices.Count > 0) untouched++; continue; }
                foreach (var c in choices.Where(c => !ReferenceEquals(c.Source, item.Job.BurnSubtitle))) c.Selected = c.Language == "" || keep.Contains(c.Language);
            }
        }, refresh: true);
        Show(untouched == 0 ? T("Dil seçimi uygulandı.") : F($"Dil seçimi uygulandı. {untouched} dosyada bu dillerde ses olmadığı için sesler korundu."),
            untouched == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private bool _detecting;

    private async Task DetectAsync()
    {
        var selected = Selected.Where(i => i.Job.File.Video is not null).ToList();
        if (_detecting || selected.Count == 0) return;
        _detecting = true;
        try
        {
            _detected.Visibility = Visibility.Visible;
            _detected.Text = T("Örnek kareler inceleniyor…");
            SourceGuess? first = null;
            foreach (var item in selected)
            {
                var guess = await SourceDetector.DetectAsync(item.Job.File);
                item.Job.Tune = guess.Tune;
                item.MarkChanged();
                first ??= guess;
            }
            _detected.Text = F($"Tahmin: {first!.Reason}. Gerekirse değiştirebilirsin.");
            LoadEditor();
        }
        catch { _detected.Text = ""; throw; }
        finally { _detecting = false; }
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
        if (_searching.IsActive || _shown is not { } item) return;
        List<MetadataMatch> matches;
        _searching.IsActive = true;
        try { matches = await search(new OnlineMetadata(_http, _settings), item.Job); }
        finally { _searching.IsActive = false; }
        if (matches.Count == 0) { Show(T("Eşleşme bulunamadı. Başlığı veya sanatçıyı düzeltip yeniden dene."), InfoBarSeverity.Informational); return; }

        var list = new ListView { MaxHeight = 420, MinWidth = 420 };
        foreach (var m in matches)
        {
            var main = Ui.Text(m.Tags.GetValueOrDefault("title", T("Adsız")), "BodyStrong");
            var detail = Ui.Secondary(string.Join(" · ", new[] { "artist", "album", "date" }.Select(k => m.Tags.GetValueOrDefault(k, "")).Where(v => v != "")));
            var row = Ui.Columns(12, (Ui.Column(0, main, detail), 1), (Ui.Chip(Describe.Percent(m.Score / 100.0), m.Score >= 80 ? Tone.Success : m.Score >= 50 ? Tone.Caution : Tone.Neutral), 0));
            row.Padding = new Thickness(0, 8, 0, 8);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, m.ToString());
            list.Items.Add(row);
        }
        list.SelectedIndex = 0;
        if (await Dialog(F($"{matches[0].Source} sonuçları"), list, T("Alanlara aktar")) != ContentDialogResult.Primary || list.SelectedIndex < 0) return;
        // Yalnızca alanlar dolar; dosyaya "İşle" ile yazılır.
        foreach (var (k, v) in matches[list.SelectedIndex].Tags) item.Job.Tags[k] = v;
        item.MarkChanged();
        LoadEditor();
    }
}
