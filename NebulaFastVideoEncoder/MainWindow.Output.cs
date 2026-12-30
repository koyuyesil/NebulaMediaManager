using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Çıktı klasörü, dosya adı düzeni ve özel biçim pencereleri.</summary>
public sealed partial class MainWindow
{
    private static readonly (string Text, string Template)[] NamePresets =
    [
        ("Mevcut ad", OutputName.Default),
        ("Başlık", "{başlık}"),
        ("Sanatçı - Başlık", "{sanatçı} - {başlık}"),
        ("No - Başlık", "{no} - {başlık}"),
        ("Sanatçı / Albüm / No - Başlık (klasörlü)", @"{sanatçı}\{albüm}\{no} - {başlık}"),
        ("Başlık (Yıl)", "{başlık} ({yıl})"),
        ("Mevcut ad [çözünürlük video ses]", "{ad} [{çözünürlük} {video} {ses}]"),
    ];

    private static readonly (string Text, string Template)[] FallbackPresets =
    [
        ("Mevcut ad", OutputName.Default),
        ("Mevcut ad - Sıra", "{ad} - {sıra}"),
        ("Mevcut ad [CRC]", "{ad} [{crc}]"),
        ("Mevcut ad [çözünürlük video ses]", "{ad} [{çözünürlük} {video} {ses}]"),
        ("Mevcut ad [çözünürlük video ses] [CRC]", "{ad} [{çözünürlük} {video} {ses}] [{crc}]"),
    ];

    private NameFormat NameFormat => new(_settings.NameTemplate, _settings.NameFallback);

    /// <summary>Etiketi elle değişmemiş olsa da adı düzene uymayan ses dosyası.</summary>
    private bool WantsRename(FileItem i) => _settings.RenameTagged && i.TagsOnly && _settings.NameTemplate != OutputName.Default &&
        OutputName.Build(i.Job, NameFormat, inPlace: true) != Path.GetFileNameWithoutExtension(i.Job.File.Path);

    private string? OutputFolder => _settings.OutputFolder == "" ? null : _settings.OutputFolder;

    /// <summary>Çıktı kaynağın yerine geçemiyorsa "Üzerine yaz" anlamsızdır; kapatılır.</summary>
    private bool CanOverwrite => OutputFolder is null && _settings.NameTemplate == OutputName.Default;

    private void ShowOutput()
    {
        var folder = OutputFolder is { } f ? Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } name ? name : f : T("Kaynakla aynı klasör");
        _outputText.Text = folder;
        ToolTipService.SetToolTip(_output, string.Join('\n', T("Çıktı ayarları"), OutputFolder ?? T("Kaynakla aynı klasör"), OutputName.Localize(_settings.NameTemplate)));
        if (!CanOverwrite) _overwrite.IsOn = false;
        _overwrite.IsEnabled = CanOverwrite && _cts is null;
        FillNaming();
    }

    private bool _fillingNames;
    private string? _ownTemplate;

    /// <summary>Alt çubuktaki liste: hazır düzenler, varsa kullanıcının kendi düzeni ve düzen yazma seçeneği.</summary>
    private void FillNaming()
    {
        _fillingNames = true;
        List<(string, object?)> choices = [.. NamePresets.Select(p => (T(p.Text), (object?)p.Template))];
        // Kullanıcının düzeni, başka bir düzene geçilse de bu oturumda listede kalır.
        if (!NamePresets.Any(p => p.Template == _settings.NameTemplate)) _ownTemplate = _settings.NameTemplate;
        if (_ownTemplate is not null) choices.Add((OutputName.Localize(_ownTemplate), _ownTemplate));
        choices.Add((T("Kendi düzenini yaz…"), null));
        FillChoices(_naming, choices, choices.FindIndex(c => _settings.NameTemplate.Equals(c.Item2)));
        ToolTipService.SetToolTip(_naming, F($"Çıktı dosyasının adı: {OutputName.Localize(_settings.NameTemplate)}"));
        _fillingNames = false;
    }

    private void ChangeNaming()
    {
        if (_cts is not null || _naming.SelectedItem is not ComboBoxItem item) return;
        if (item.Tag is not string template)
        {
            FillNaming(); // vazgeçilirse eski seçim görünsün
            Run(ShowOutputAsync);
            return;
        }
        if (template == _settings.NameTemplate) return;
        _settings.NameTemplate = template;
        _settings.Save();
        ShowOutput();
        UpdateQueueText();
        if (template != OutputName.Default && !_settings.RenameTagged && _items.Any(i => i.TagsOnly))
            Show(T("Dönüştürülmeyen ses dosyalarının adı değişmez. Onlar da değişsin istersen Çıktı ayarları'nda (klasör düğmesi) açabilirsin."), InfoBarSeverity.Informational);
    }

    private async Task ShowOutputAsync()
    {
        if (_cts is not null) return;
        var folder = OutputFolder;
        var folderText = Ui.Text("");
        folderText.VerticalAlignment = VerticalAlignment.Center;
        var same = new Button { Content = T("Kaynakla aynı"), MinHeight = 40 };
        var pick = new Button { Content = T("Klasör seç…"), MinHeight = 40 };

        ContentDialog? dialog = null;
        TextBox? active = null;
        var preview = Ui.Text("", "BodyStrong");
        var fallbackPreview = Ui.Text("", "BodyStrong");
        var rename = new CheckBox { Content = T("Dönüştürülmeyen ses dosyalarının kendisini de yeniden adlandır"), IsChecked = _settings.RenameTagged };
        var (presets, template) = Pattern(T("Etiketi olan dosyalar"), NamePresets, _settings.NameTemplate);
        var (fallbackPresets, fallback) = Pattern(T("Etiketi olmayan dosyalar"), FallbackPresets, _settings.NameFallback);
        active = template;
        var fallbackPart = Ui.Column(4, fallbackPresets, fallback, fallbackPreview);
        var tokens = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 116, ItemHeight = 40 };
        var sample = Selected.FirstOrDefault() ?? _items.FirstOrDefault();

        (ComboBox, TextBox) Pattern(string header, (string Text, string Template)[] options, string value)
        {
            var list = new ComboBox { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = T("Kendi düzenin") };
            foreach (var o in options) list.Items.Add(T(o.Text));
            var box = new TextBox { Text = OutputName.Localize(value) };
            Ui.Labeled(box, F($"{header}: düzen"));
            void Match()
            {
                int index = Array.FindIndex(options, o => o.Template == OutputName.Normalize(box.Text));
                if (list.SelectedIndex != index) list.SelectedIndex = index;
            }
            Match();
            list.SelectionChanged += (_, _) => { if (list.SelectedIndex >= 0) box.Text = OutputName.Localize(options[list.SelectedIndex].Template); };
            box.TextChanged += (_, _) => Match();
            box.GotFocus += (_, _) => active = box;
            return (list, box);
        }

        string Example(string pattern) => OutputName.Validate(pattern) ?? (sample is null ? "" :
            T("Örnek:") + " " + OutputName.Build(sample.Job, new(pattern, pattern), crc: "A1B2C3D4", inPlace: sample.TagsOnly) +
            (sample.TagsOnly ? Path.GetExtension(sample.Job.File.Path) : ContainerRules.Extension(sample.Job.Target)));

        void Update()
        {
            folderText.Text = folder ?? T("Her çıktı, kendi kaynağının yanına yazılır");
            bool usesTags = OutputName.UsesTags(template.Text);
            fallbackPart.Visibility = usesTags ? Visibility.Visible : Visibility.Collapsed;
            if (!usesTags) active = template;
            if (dialog is not null) dialog.IsPrimaryButtonEnabled = OutputName.Validate(template.Text) is null && (!usesTags || OutputName.Validate(fallback.Text) is null);
            (preview.Text, fallbackPreview.Text) = (Example(template.Text), Example(fallback.Text));
        }

        template.TextChanged += (_, _) => Update();
        fallback.TextChanged += (_, _) => Update();
        foreach (var (token, meaning) in OutputName.Tokens)
        {
            var button = Ui.Labeled(new Button { Content = OutputName.Localize(token), MinHeight = 36, Width = 110, Padding = new Thickness(4) }, $"{OutputName.Localize(token)}: {T(meaning)}");
            button.Click += (_, _) =>
            {
                int at = active.SelectionStart;
                active.Text = active.Text.Remove(at, active.SelectionLength).Insert(at, OutputName.Localize(token));
                active.SelectionStart = at + OutputName.Localize(token).Length;
            };
            tokens.Children.Add(button);
        }
        same.Click += (_, _) => { folder = null; Update(); };
        pick.Click += (_, _) => Run(async () =>
        {
            if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is { } picked) folder = picked.Path;
            Update();
        });

        var panel = Ui.Column(12,
            Ui.Text(T("Klasör"), "BodyStrong"), folderText, Ui.Row(pick, same),
            Ui.Text(T("Dosya adı"), "BodyStrong"), Ui.Column(4, presets, template, preview), fallbackPart,
            Ui.Column(4, Ui.Secondary(T("Son dokunduğun düzene eklenir. \\ işareti alt klasör açar. mp3tag yazımı da geçerlidir: %artist% - %title%")), tokens),
            rename);
        if (await Dialog(T("Çıktı ayarları"), panel, T("Kaydet"), d => { dialog = d; Update(); }) != ContentDialogResult.Primary) return;
        (_settings.OutputFolder, _settings.NameTemplate) = (folder ?? "", OutputName.Normalize(template.Text.Trim()));
        if (OutputName.Validate(fallback.Text) is null) _settings.NameFallback = OutputName.Normalize(fallback.Text.Trim());
        _settings.RenameTagged = rename.IsChecked == true;
        UpdateQueueText();
        _settings.Save();
        ShowOutput();
    }

    /// <param name="current">Düzenlenecek biçim; yeni biçimde null.</param>
    private async Task EditFormatAsync(CustomFormat? current)
    {
        if (_cts is not null) return;
        bool audioOnly = Selected.Count > 0 && Selected.All(i => i.Job.File.Video is null);
        var containers = Enum.GetValues<Container>().Where(c => c.IsAudio() || !audioOnly || c == current?.Target).ToArray();
        var f = current ?? new CustomFormat { Target = audioOnly ? Container.M4a : Container.Mp4 };
        int[] heights = [0, 2160, 1440, 1080, 720, 480, 360], rates = [0, 96, 128, 160, 192, 256, 320];

        var name = new TextBox { Header = "Ad", Text = f.Name, PlaceholderText = T("Örneğin: Telefon için"), MaxLength = 40 };
        var target = Choice(T("Dosya türü"), [.. containers.Select(Describe.Container)]);
        var video = Choice(T("Video biçimi"));
        var height = Choice(T("En büyük çözünürlük"), [.. heights.Select(h => h == 0 ? T("Özgün boyut") : $"{h}p")]);
        var crf = new Slider { Header = T("Video kalitesi"), Minimum = 14, Maximum = 28, Value = f.Crf, IsThumbToolTipEnabled = false };
        var crfText = Ui.Secondary(Describe.Quality(f.Crf));
        var preset = Choice(T("Kodlama hızı"), PresetNames);
        var audio = Choice(T("Ses biçimi"));
        var rate = Choice(T("Ses bit hızı"), [.. rates.Select(r => r == 0 ? T("Otomatik") : $"{r} kb/s")]);
        var stereo = new CheckBox { Content = T("Çok kanallı sesi stereoya indir"), IsChecked = f.Stereo };
        var error = Ui.Secondary();
        var gpuInfo = GpuInfo();
        var videoPart = Ui.Column(12, Ui.Columns(12, (video, 1), (height, 1)), gpuInfo, Ui.Column(0, crf, crfText), preset);
        IReadOnlyList<VideoCodec> videoCodecs = [];
        IReadOnlyList<AudioCodec> audioCodecs = [];
        ContentDialog? dialog = null;

        void FillCodecs(VideoCodec wantedVideo, AudioCodec wantedAudio)
        {
            var c = containers[target.SelectedIndex];
            (videoCodecs, audioCodecs) = (Formats.VideoCodecs(c), Formats.AudioCodecs(c));
            Fill(video, videoCodecs.Select(v => (CanUseGpu(v) ? "⚡ " : "") + Describe.Codec(v)), Math.Max(0, videoCodecs.ToList().IndexOf(wantedVideo)));
            Fill(audio, audioCodecs.Select(a => Describe.Codec(a, c)), Math.Max(0, audioCodecs.ToList().IndexOf(wantedAudio)));
            videoPart.Visibility = videoCodecs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            audio.IsEnabled = audioCodecs.Count > 1;
        }
        static void Fill(ComboBox box, IEnumerable<string> items, int index)
        {
            box.Items.Clear();
            foreach (var i in items) box.Items.Add(i);
            box.SelectedIndex = box.Items.Count == 0 ? -1 : index;
        }
        void Validate()
        {
            var text = name.Text.Trim();
            error.Text = text == "" ? T("Kaydetmek için bir ad yaz.")
                : text != current?.Name && _settings.CustomFormats.Any(x => x.Name.Equals(text, StringComparison.CurrentCultureIgnoreCase)) ? T("Bu adda bir biçim zaten var.") : "";
            if (dialog is not null) dialog.IsPrimaryButtonEnabled = error.Text == "";
        }

        target.SelectedIndex = Array.IndexOf(containers, f.Target);
        height.SelectedIndex = Math.Max(0, Array.IndexOf(heights, f.MaxHeight));
        rate.SelectedIndex = Math.Max(0, Array.IndexOf(rates, f.AudioKbps));
        preset.SelectedIndex = Math.Max(0, Array.IndexOf(Presets, f.Preset));
        FillCodecs(f.Video, f.Audio);
        target.SelectionChanged += (_, _) => FillCodecs(
            video.SelectedIndex >= 0 ? videoCodecs[video.SelectedIndex] : VideoCodec.Auto,
            audio.SelectedIndex >= 0 ? audioCodecs[audio.SelectedIndex] : AudioCodec.Auto);
        void ShowFast() { if (video.SelectedIndex >= 0) ShowGpuFor(gpuInfo, videoCodecs[video.SelectedIndex], containers[target.SelectedIndex]); }
        video.SelectionChanged += (_, _) => ShowFast();
        ShowFast();
        crf.ValueChanged += (_, _) => crfText.Text = Describe.Quality((int)crf.Value);
        name.TextChanged += (_, _) => Validate();

        var panel = Ui.Column(12, name, target, videoPart, Ui.Columns(12, (audio, 1), (rate, 1)), stereo,
            Ui.Secondary(T("Seçtiğin biçimde olan akışlar yeniden kodlanmaz, kopyalanır.")), error);
        if (await Dialog(current is null ? T("Yeni özel biçim") : T("Özel biçimi düzenle"), panel, T("Kaydet ve uygula"), d => { dialog = d; Validate(); }) != ContentDialogResult.Primary) return;

        var saved = new CustomFormat
        {
            Name = name.Text.Trim(), Target = containers[target.SelectedIndex],
            Video = video.SelectedIndex >= 0 ? videoCodecs[video.SelectedIndex] : VideoCodec.Auto,
            MaxHeight = heights[height.SelectedIndex], Crf = (int)crf.Value, Preset = Presets[preset.SelectedIndex],
            Audio = audioCodecs[audio.SelectedIndex], AudioKbps = rates[rate.SelectedIndex], Stereo = stereo.IsChecked == true,
        };
        int index = current is null ? -1 : _settings.CustomFormats.FindIndex(x => x.Name == current.Name);
        if (index < 0) _settings.CustomFormats.Add(saved); else _settings.CustomFormats[index] = saved;
        _settings.Save();
        // Aynı biçimi kullanan ve henüz işlenmemiş diğer dosyalar da güncellenir.
        if (current is not null) foreach (var i in _items.Where(i => !i.Done && i.Job.CustomName == current.Name)) i.Apply(saved);
        ApplyFormat(saved);
    }

    private void ApplyFormat(CustomFormat format)
    {
        // Video taşıyıcısı ses dosyasına uygulanmaz.
        foreach (var i in Selected) if (i.Job.File.Video is not null || format.Target.IsAudio()) i.Apply(format);
        Refresh();
    }

    private async Task DeleteFormatAsync(CustomFormat format)
    {
        if (await Dialog(T("Özel biçim silinsin mi?"), F($"“{format.Name}” listeden kaldırılır. Bu biçimi seçtiğin dosyaların ayarları değişmez."), T("Sil")) != ContentDialogResult.Primary) return;
        _settings.CustomFormats.RemoveAll(x => x.Name == format.Name);
        _settings.Save();
        LoadEditor();
    }
}
