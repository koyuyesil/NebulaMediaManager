using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Video, sesler, altyazılar ve metaveri ağacı. İşaretli olanlar hedefe taşınır; her satır başına geleceği yazar.</summary>
internal sealed partial class StreamTree : StackPanel
{
    private static readonly string[] CommonLanguages =
        ["", "tur", "eng", "jpn", "deu", "fra", "spa", "ita", "rus", "ara", "kor", "zho", "por", "aze"];

    public StreamTree() => Spacing = 8;

    /// <summary>Kullanıcı bir seçimi veya parça bilgisini değiştirdi.</summary>
    public event Action? Changed;

    public void Load(FileItem item)
    {
        Children.Clear();
        var job = item.Job;
        AddStreams(item, StreamType.Video, T("Video"), "\uE714");
        AddStreams(item, StreamType.Audio, T("Sesler"), "\uE767");
        AddStreams(item, StreamType.Subtitle, T("Altyazılar"), "\uED1E");

        var metadata = new List<(CheckBox, UIElement)>
        {
            Option(T("Etiketler"), T("Başlık, sanatçı, tarih ve diğer alanlar"), job.KeepTags, v => job.KeepTags = v),
        };
        if (job.File.HasChapters) metadata.Add(Option(T("Bölümler"), F($"{job.File.ChapterCount} bölüm"), job.KeepChapters, v => job.KeepChapters = v));
        if (job.File.CoverIndex >= 0) metadata.Add(Option(T("Kapak resmi"), job.File.CoverIsPng ? "PNG" : "JPEG", job.KeepCover, v => job.KeepCover = v));
        if (job.File.AttachmentCount > 0)
            metadata.Add(Option(T("Yazı tipleri ve ekler"), job.Target == Container.Mkv ? F($"{job.File.AttachmentCount} dosya") : F($"{job.File.AttachmentCount} dosya, yalnızca MKV taşır"),
                job.KeepAttachments, v => job.KeepAttachments = v, job.Target == Container.Mkv));
        AddGroup(T("Metaveri"), "\uE8EC", metadata);
    }

    private void AddStreams(FileItem item, StreamType type, string title, string glyph)
    {
        var rows = new List<(CheckBox, UIElement)>();
        bool opusTaken = false;
        foreach (var choice in item.Job.Choices.Where(c => c.Source.Type == type))
        {
            var plan = ContainerRules.Plan(choice.Source, item.Job, item.Compatibility);
            bool supported = item.TagsOnly || plan.Action != StreamAction.Unsupported;
            var (label, tone) = item.TagsOnly ? (T("Dokunulmaz"), Tone.Neutral) : plan.Action switch
            {
                StreamAction.Copy => (T("Kopyala"), Tone.Success),
                StreamAction.Convert => (T("Dönüştür"), Tone.Info),
                StreamAction.Encode => (T("Kodla"), Tone.Caution),
                _ => (T("Taşınamaz"), Tone.Critical),
            };
            var note = item.TagsOnly ? "" : plan.Note;
            if (!item.TagsOnly && item.Job.Target.IsAudio() && type == StreamType.Audio && choice.Selected)
            {
                if (opusTaken) (label, tone, note) = (T("Atlanır"), Tone.Neutral, T("Ses dosyası tek ses taşır"));
                opusTaken = true;
            }
            if (!choice.Selected && supported) (label, tone, note) = (T("Çıkarılır"), Tone.Neutral, "");
            bool burned = supported && !item.TagsOnly && ReferenceEquals(choice.Source, item.Job.BurnSubtitle);
            if (burned) (label, tone, note) = (T("Gömülür"), Tone.Info, T("görüntüye işlenir; Gelişmiş sekmesinden değiştirilir"));
            rows.Add(StreamRow(choice, supported, label, tone, note, item.TagsOnly || burned, burned));
        }
        if (rows.Count > 0) AddGroup(title, glyph, rows);
    }

    private void AddGroup(string title, string glyph, List<(CheckBox Box, UIElement Row)> rows)
    {
        var usable = rows.Where(r => r.Box.IsEnabled).Select(r => r.Box).ToList();
        int on = usable.Count(b => b.IsChecked == true);
        var all = new CheckBox { IsChecked = on == 0 ? false : on == usable.Count ? true : null, IsEnabled = usable.Count > 0, MinWidth = 0 };
        AutomationProperties.SetName(all, F($"{title}: tümü"));
        all.Click += (_, _) => { foreach (var b in usable) b.IsChecked = on != usable.Count; Changed?.Invoke(); };

        var count = Ui.Secondary(rows.Count == 1 ? "" : F($"{on}/{rows.Count} seçili"));
        count.VerticalAlignment = VerticalAlignment.Center;
        var header = Ui.Text(title, "BodyStrong");
        header.VerticalAlignment = VerticalAlignment.Center;
        var panel = Ui.Column(0, Ui.Row(all, Ui.Icon(glyph), header, count));
        foreach (var (_, row) in rows) panel.Children.Add(row);
        Children.Add(Ui.Card(panel, 8));
    }

    private (CheckBox, UIElement) StreamRow(StreamChoice choice, bool supported, string label, Tone tone, string note, bool locked, bool burned)
    {
        var s = choice.Source;
        var title = s.Type == StreamType.Video ? Describe.Stream(s) : $"{Describe.Language(choice.Language)} · {Describe.Stream(s)}";
        var details = new List<string>();
        if (choice.Title != "") details.Add($"“{choice.Title}”");
        if (choice.Default) details.Add(T("varsayılan"));
        if (choice.Forced) details.Add(T("zorunlu"));
        if (note != "") details.Add(note);

        var box = Check(title, (choice.Selected || burned) && supported, supported && !locked, v => choice.Selected = v);
        var edit = Ui.Labeled(new Button { Content = Ui.Icon("\uE70F", 14), MinWidth = 40, MinHeight = 40, Visibility = locked ? Visibility.Collapsed : Visibility.Visible },
            F($"Düzenle: {title}"));
        edit.Style = Ui.Themed("Button", "Background=Transparent", "BorderThickness=0", "CornerRadius=4");
        edit.Flyout = EditFlyout(choice);
        return (box, Row(box, title, string.Join(" · ", details), Ui.Chip(label, tone), edit));
    }

    private (CheckBox, UIElement) Option(string title, string detail, bool on, Action<bool> set, bool enabled = true)
    {
        var box = Check(title, on && enabled, enabled, set);
        return (box, Row(box, title, detail));
    }

    private CheckBox Check(string name, bool on, bool enabled, Action<bool> set)
    {
        var box = new CheckBox { IsChecked = on, IsEnabled = enabled, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(box, name);
        box.Checked += (_, _) => set(true);
        box.Unchecked += (_, _) => set(false);
        box.Click += (_, _) => Changed?.Invoke();
        return box;
    }

    private Grid Row(CheckBox box, string title, string detail, params UIElement[] trailing)
    {
        var text = Ui.Column(0, Ui.Text(title));
        if (detail != "") text.Children.Add(Ui.Secondary(detail));
        text.VerticalAlignment = VerticalAlignment.Center;
        var row = Ui.Columns(8, [(box, 0), (text, 1), .. trailing.Select(t => (t, 0.0))]);
        row.MinHeight = 48;
        row.Padding = new Thickness(28, 0, 0, 0);
        // Yazıya dokunmak da seçimi değiştirir; küçük kutuyu tutturmak gerekmez.
        text.Tapped += (_, _) => { if (!box.IsEnabled) return; box.IsChecked = box.IsChecked != true; Changed?.Invoke(); };
        return row;
    }

    private Flyout EditFlyout(StreamChoice choice)
    {
        var title = new TextBox { Header = T("Parça adı"), Text = choice.Title, PlaceholderText = T("Örneğin: Yönetmen yorumu") };
        var codes = CommonLanguages.Contains(choice.Language) ? CommonLanguages : [.. CommonLanguages, choice.Language];
        var language = new ComboBox { Header = T("Dil"), HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var c in codes) language.Items.Add(Describe.Language(c));
        language.SelectedIndex = Array.IndexOf(codes, choice.Language);
        var isDefault = new CheckBox { Content = T("Varsayılan parça"), IsChecked = choice.Default };
        var forced = new CheckBox { Content = T("Zorunlu (yalnızca yabancı bölümler)"), IsChecked = choice.Forced };
        var flyout = new Flyout();
        var apply = new Button { Content = T("Uygula"), HorizontalAlignment = HorizontalAlignment.Stretch, Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        apply.Click += (_, _) =>
        {
            (choice.Title, choice.Language) = (title.Text.Trim(), codes[language.SelectedIndex]);
            (choice.Default, choice.Forced) = (isDefault.IsChecked == true, forced.IsChecked == true);
            flyout.Hide();
            Changed?.Invoke();
        };
        var panel = Ui.Column(12, title, language, isDefault, forced, apply);
        panel.Width = 280;
        flyout.Content = panel;
        return flyout;
    }
}
