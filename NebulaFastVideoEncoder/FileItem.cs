using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder;

/// <summary>Listedeki bir dosyanın durumu. Görünümü FileCard'dır.</summary>
internal sealed class FileItem
{
    public FileItem(MediaFile file) => Load(file);

    public Job Job { get; private set; } = null!;
    public Compatibility Compatibility { get; private set; } = null!;
    /// <summary>Hedef taşıyıcı yok: yalnızca ses etiketleri yerinde güncellenir.</summary>
    public bool TagsOnly { get; private set; }
    public bool Done { get; private set; }
    public bool Edited { get; private set; }
    public byte[]? Thumbnail { get; set; }
    public string? ResultPath { get; private set; }
    /// <summary>İşlem sonucu veya ilerleme yazısı; boşsa uyumluluk gösterilir.</summary>
    public string Status { get; private set; } = "";
    public bool Failed { get; private set; }
    public double? Progress { get; private set; }

    public event Action? Changed;

    public Profile? Profile => TagsOnly ? Core.Profile.TagsOnly : Profiles.Current(Job);
    /// <summary>Seçilen amacın veya özel biçimin adı.</summary>
    public string GoalText => Job.CustomName ?? (Profile is { } p ? Describe.Profile(p).Title : "");
    public Profile? Recommended => Profiles.Recommend(Job.File, Compatibility);
    /// <summary>Kullanıcı bir şey değiştirmediyse yapılacak iş yok.</summary>
    public bool NothingToDo => !Edited && (TagsOnly || Compatibility.Status == CompatibilityStatus.Universal);
    public bool NeedsAttention => Compatibility.Status != CompatibilityStatus.Universal;

    public string StatusText => Compatibility.Status switch
    {
        CompatibilityStatus.Universal => T("Evrensel uyumlu"),
        CompatibilityStatus.FixWithoutEncoding => T("Kodlamadan düzelir"),
        CompatibilityStatus.Partial => T("Kısmen uyumlu"),
        _ => T("Encode önerilir"),
    };

    private void Load(MediaFile file)
    {
        Job = new Job(file) { Gpu = Job?.Gpu };
        Compatibility = CompatibilityChecker.Check(file);
        TagsOnly = file.Video is null;
        // Ses etiketleri yerinde değişir; ek alanlar ancak kullanıcı isterse silinir.
        Job.CleanTags = !TagsOnly;
    }

    /// <summary>Uyumluluk gerekçeleri üretildikleri dilde saklanır; dil değişince yenilenir.</summary>
    public void Relocalize() => Compatibility = CompatibilityChecker.Check(Job.File);

    public void Reset()
    {
        Load(Job.File);
        MarkChanged();
        Edited = false;
        Changed?.Invoke();
    }

    public void Apply(Profile profile)
    {
        TagsOnly = profile == Core.Profile.TagsOnly;
        Profiles.Apply(Job, profile);
        MarkChanged();
    }

    public void Apply(CustomFormat format)
    {
        TagsOnly = false;
        format.Apply(Job);
        MarkChanged();
    }

    /// <summary>
    /// Görüntüye gömülecek altyazıyı seçer. Gömülen altyazı ayrıca taşınmaz, yoksa ekranda iki kez görünür;
    /// vazgeçilince eski seçimine döner.
    /// </summary>
    public void Burn(MediaStream? subtitle)
    {
        if (ChoiceOf(Job.BurnSubtitle) is { } old) old.Selected = _carriedBeforeBurn;
        Job.BurnSubtitle = subtitle;
        if (ChoiceOf(subtitle) is { } burned) (_carriedBeforeBurn, burned.Selected) = (burned.Selected, false);
        MarkChanged();
    }

    private bool _carriedBeforeBurn;
    private StreamChoice? ChoiceOf(MediaStream? s) => s is null ? null : Job.Choices.FirstOrDefault(c => ReferenceEquals(c.Source, s));

    public void MarkChanged()
    {
        (Done, Failed, Edited, Status, Progress) = (false, false, true, "", null);
        Changed?.Invoke();
    }

    public void ShowProgress(double value)
    {
        (Progress, Status) = (value, Describe.Percent(value));
        Changed?.Invoke();
    }

    public void Finish(string text, bool done, bool failed = false, string? result = null)
    {
        (Status, Done, Failed, Progress, ResultPath) = (text, done, failed, null, result ?? ResultPath);
        Changed?.Invoke();
    }
}
