namespace NebulaFastVideoEncoder.Core;

/// <summary>Kullanıcının tek dokunuşla seçtiği amaç.</summary>
public enum Profile { QuickFix, PlayAnywhere, Archive, Web, AudioOnly, TagsOnly }

public static class Profiles
{
    public static void Apply(Job job, Profile profile)
    {
        job.ClearCustom();
        (job.Target, job.Mode) = profile switch
        {
            Profile.QuickFix => (Container.Mp4, EncodeMode.OnlyIfContainerRequires),
            Profile.PlayAnywhere => (Container.Mp4, EncodeMode.IfRecommended),
            Profile.Archive => (Container.Mkv, EncodeMode.OnlyIfContainerRequires),
            Profile.Web => (Container.WebM, EncodeMode.OnlyIfContainerRequires),
            Profile.AudioOnly => (job.Target.IsAudio() ? job.Target : Container.M4a, EncodeMode.OnlyIfContainerRequires),
            _ => (job.Target, job.Mode),
        };
    }

    /// <summary>Ayarlar bir amaca uymuyorsa (elle değiştirilmişse) null.</summary>
    public static Profile? Current(Job job) => job.CustomName is not null ? null : (job.Target, job.Mode) switch
    {
        (Container.Mp4, EncodeMode.OnlyIfContainerRequires) => Profile.QuickFix,
        (Container.Mp4, EncodeMode.IfRecommended) => Profile.PlayAnywhere,
        (Container.Mkv, EncodeMode.OnlyIfContainerRequires) => Profile.Archive,
        (Container.WebM, EncodeMode.OnlyIfContainerRequires) => Profile.Web,
        (Container.M4a or Container.Mp3 or Container.Opus, EncodeMode.OnlyIfContainerRequires) => Profile.AudioOnly,
        _ => null,
    };

    /// <summary>Evrensel uyumlu dosyada null: yapılacak bir şey yok.</summary>
    public static Profile? Recommend(MediaFile file, Compatibility c)
    {
        if (file.Video is null) return Profile.TagsOnly;
        if (c.EncodeVideo || c.EncodeAudio) return Profile.PlayAnywhere;
        return c.Status == CompatibilityStatus.Universal ? null : Profile.QuickFix;
    }
}

/// <summary>İşlem başlamadan önce ne olacağının özeti.</summary>
public sealed record JobSummary(int Copied, int Converted, int Encoded, int Dropped, bool EncodesVideo, bool Burns = false, bool OnGpu = false)
{
    public static JobSummary Of(Job job)
    {
        var plans = FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(job.File));
        int Count(StreamAction a) => plans.Count(p => p.Plan.Action == a);
        bool encodesVideo = plans.Any(p => p.Plan.Action == StreamAction.Encode && p.Choice.Source.Type == StreamType.Video);
        bool burns = encodesVideo && job.BurnSubtitle is not null;
        // Gömülen altyazı ayrı parça olarak taşınmaz ama kaybolmuş da sayılmaz.
        int burned = burns && !plans.Any(p => ReferenceEquals(p.Choice.Source, job.BurnSubtitle)) ? 1 : 0;
        return new(Count(StreamAction.Copy), Count(StreamAction.Convert), Count(StreamAction.Encode),
            job.Choices.Count - plans.Count - burned, encodesVideo, burns, plans.Any(p => GpuEncoder.Is(p.Plan.Codec)));
    }

    public override string ToString()
    {
        if (Copied + Converted + Encoded == 0) return T("Taşınacak akış seçilmedi");
        var parts = new List<string>();
        if (Copied > 0) parts.Add(F($"{Copied} akış aynen kopyalanır"));
        if (Converted > 0) parts.Add(F($"{Converted} altyazı dönüştürülür"));
        if (Encoded > 0) parts.Add(F($"{Encoded} akış yeniden kodlanır"));
        if (Burns) parts.Add(T("1 altyazı görüntüye gömülür"));
        if (Dropped > 0) parts.Add(F($"{Dropped} akış çıkarılır"));
        return string.Join(" · ", parts);
    }
}
