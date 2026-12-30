namespace NebulaFastVideoEncoder.Core;

public enum StreamType { Video, Audio, Subtitle }
public enum Container { Mkv, Mp4, WebM, Opus, M4a, Mp3 }

/// <summary>Dosya içindeki veya yanındaki tek bir akış.</summary>
public sealed record MediaStream
{
    public required StreamType Type { get; init; }
    /// <summary>FFmpeg'deki mutlak akış numarası.</summary>
    public int Index { get; init; }
    /// <summary>Aynı türdeki akışlar arasındaki sıra (libass "si" değeri).</summary>
    public int TypeIndex { get; init; }
    /// <summary>MediaInfo biçim adı: AVC, HEVC, AAC, ASS...</summary>
    public required string Format { get; init; }
    public string Profile { get; init; } = "";
    public double Level { get; init; }
    public int BitDepth { get; init; }
    public string Chroma { get; init; } = "";
    public int Width { get; init; }
    public int Height { get; init; }
    public double Fps { get; init; }
    public int Refs { get; init; }
    public bool Interlaced { get; init; }
    public bool Hdr { get; init; }
    public long BitRate { get; init; }
    public int Channels { get; init; }
    public string Title { get; init; } = "";
    /// <summary>ISO 639-2 kodu (tur, eng) veya boş.</summary>
    public string Language { get; init; } = "";
    public bool Default { get; init; }
    public bool Forced { get; init; }
    public string EncoderSettings { get; init; } = "";
    /// <summary>Yalnızca dosyanın yanındaki altyazılarda dolu.</summary>
    public string? ExternalPath { get; init; }

    public bool IsImageSubtitle => Type == StreamType.Subtitle && Format is "PGS" or "VobSub" or "DVB Subtitle";
    public int Macroblocks => (Width + 15) / 16 * ((Height + 15) / 16);
}

public sealed record MediaFile
{
    public required string Path { get; init; }
    public string ContainerFormat { get; init; } = "";
    public TimeSpan Duration { get; init; }
    public IReadOnlyDictionary<string, string> Tags { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<MediaStream> Streams { get; init; } = [];
    /// <summary>Kapak resminin FFmpeg akış numarası; yoksa -1.</summary>
    public int CoverIndex { get; init; } = -1;
    public bool CoverIsPng { get; init; }
    public int AttachmentCount { get; init; }
    public int ChapterCount { get; init; }
    public bool HasChapters => ChapterCount > 0;

    public string Name => System.IO.Path.GetFileName(Path);
    public IEnumerable<MediaStream> Of(StreamType type) => Streams.Where(s => s.Type == type);
    public MediaStream? Video => Of(StreamType.Video).FirstOrDefault();
}

/// <summary>Ağaçta kullanıcının değiştirebildiği akış durumu.</summary>
public sealed class StreamChoice(MediaStream source)
{
    public MediaStream Source { get; } = source;
    public bool Selected { get; set; } = true;
    public string Title { get; set; } = source.Title;
    public string Language { get; set; } = source.Language;
    public bool Default { get; set; } = source.Default;
    public bool Forced { get; set; } = source.Forced;
}

public enum EncodeMode { OnlyIfContainerRequires, IfRecommended, Always }
public enum Tune { None, Film, Animation, Grain }

/// <summary>Tek dosyanın işlenme ayarları.</summary>
public sealed class Job
{
    public const int DefaultCrf = 20;
    public const string DefaultPreset = "medium";

    public Job(MediaFile file)
    {
        File = file;
        Choices = file.Streams.Select(s => new StreamChoice(s)).ToList();
        Tags = new Dictionary<string, string>(file.Tags, StringComparer.OrdinalIgnoreCase);
    }

    public MediaFile File { get; private set; }
    /// <summary>Dosya diskte yeniden adlandırıldı.</summary>
    public void MovedTo(string path) => File = File with { Path = path };
    public List<StreamChoice> Choices { get; }
    public Dictionary<string, string> Tags { get; }
    public Container Target { get; set; } = Container.Mp4;
    /// <summary>Kapalıysa bütün dosya etiketleri silinir.</summary>
    public bool KeepTags { get; set; } = true;
    public bool KeepChapters { get; set; } = true;
    public bool KeepCover { get; set; } = true;
    public bool KeepAttachments { get; set; } = true;
    /// <summary>Düzenlenebilir alanlar dışındaki etiketleri (reklam, encoder, yorum) siler.</summary>
    public bool CleanTags { get; set; } = true;
    public EncodeMode Mode { get; set; } = EncodeMode.OnlyIfContainerRequires;
    public int Crf { get; set; } = DefaultCrf;
    public string Preset { get; set; } = DefaultPreset;
    public Tune Tune { get; set; }
    public MediaStream? BurnSubtitle { get; set; }

    // Özel biçimle gelen ayarlar. Auto: taşıyıcıya uyan akış kopyalanır, uymayan en yaygın biçime kodlanır.
    /// <summary>Uygulanan özel biçimin adı; hazır amaçlarda null.</summary>
    public string? CustomName { get; set; }
    public VideoCodec Video { get; set; }
    /// <summary>0: özgün boyut.</summary>
    public int MaxHeight { get; set; }
    public AudioCodec Audio { get; set; }
    /// <summary>0: kanal sayısına göre.</summary>
    public int AudioKbps { get; set; }
    public bool Stereo { get; set; }
    /// <summary>Video ekran kartıyla kodlanacaksa dolu; null iken işlemci kullanılır.</summary>
    public GpuSupport? Gpu { get; set; }
    /// <summary>Kart bu işi kodlayamadıysa nedeni.</summary>
    public string GpuProblem { get; set; } = "";
    /// <summary>Son çalıştırmanın ölçümü; video kodlanmadıysa null.</summary>
    public SpeedEntry? Speed { get; set; }
    /// <summary>MP3 çıktısına ID3v1 de yazar.</summary>
    public bool WriteId3v1 { get; set; }

    /// <summary>Özel biçimden hazır bir amaca dönerken artık ayar bırakmaz.</summary>
    public void ClearCustom()
    {
        if (CustomName is not null) (Crf, Preset) = (DefaultCrf, DefaultPreset);
        (CustomName, Video, MaxHeight, Audio, AudioKbps, Stereo) = (null, VideoCodec.Auto, 0, AudioCodec.Auto, 0, false);
    }
}
