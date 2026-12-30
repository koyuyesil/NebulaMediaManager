using System.Text;
using System.Text.Json;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder.Tests;

public class RuleTests
{
    private static MediaStream Avc(int w = 1920, int h = 1080) => new()
    {
        Type = StreamType.Video, Format = "AVC", Profile = "High", Level = 4.1, BitDepth = 8, Chroma = "4:2:0",
        Width = w, Height = h, Fps = 23.976, Refs = 4,
    };
    private static readonly MediaStream Aac = new() { Type = StreamType.Audio, Format = "AAC", Profile = "LC", Channels = 2, Index = 1 };
    private static MediaFile FileWith(MediaStream video, MediaStream? audio = null, string container = "MP4") =>
        new() { Path = @"C:\v\a.mp4", ContainerFormat = container, Streams = [video, audio ?? Aac] };

    [Fact] public void Standard_file_is_universal() =>
        Assert.Equal(CompatibilityStatus.Universal, CompatibilityChecker.Check(FileWith(Avc())).Status);

    [Fact] public void Mkv_only_needs_remux() =>
        Assert.Equal(CompatibilityStatus.FixWithoutEncoding, CompatibilityChecker.Check(FileWith(Avc(), container: "Matroska")).Status);

    [Fact] public void Wrong_level_label_is_fixed_without_encoding()
    {
        var c = CompatibilityChecker.Check(FileWith(Avc() with { Level = 5.1 }));
        Assert.True(c.FixLevel);
        Assert.Equal(CompatibilityStatus.FixWithoutEncoding, c.Status);
    }

    public static TheoryData<MediaStream> NeedsEncode => new()
    {
        Avc() with { BitDepth = 10, Profile = "High 10" }, Avc() with { Chroma = "4:4:4", Profile = "High 4:4:4 Predictive" },
        Avc() with { Refs = 5 }, Avc() with { Fps = 59.94 }, Avc() with { Interlaced = true },
        Avc() with { BitRate = 80_000_000 }, Avc(3840, 2160), Avc() with { Format = "MPEG-4 Visual" },
    };
    [Theory, MemberData(nameof(NeedsEncode))] public void Special_encodes_are_flagged(MediaStream v) =>
        Assert.Equal(CompatibilityStatus.EncodeRecommended, CompatibilityChecker.Check(FileWith(v)).Status);

    [Theory] [InlineData(1920, 1080, 4)] [InlineData(1280, 720, 9)] [InlineData(640, 360, 16)]
    public void Dxva_reference_limit(int w, int h, int refs) => Assert.Equal(refs, CompatibilityChecker.MaxRefs(Avc(w, h)));

    [Fact] public void Hevc_and_ac3_are_partial()
    {
        var c = CompatibilityChecker.Check(FileWith(Avc() with { Format = "HEVC" }, Aac with { Format = "AC-3" }));
        Assert.Equal(CompatibilityStatus.Partial, c.Status);
        Assert.True(c.EncodeAudio);
        Assert.False(c.EncodeVideo);
    }

    [Theory]
    [InlineData("ASS", Container.Mkv, StreamAction.Copy)] [InlineData("PGS", Container.Mkv, StreamAction.Copy)]
    [InlineData("ASS", Container.Mp4, StreamAction.Convert)] [InlineData("PGS", Container.Mp4, StreamAction.Unsupported)]
    [InlineData("SubRip", Container.WebM, StreamAction.Convert)] [InlineData("SubRip", Container.Opus, StreamAction.Unsupported)]
    public void Subtitle_rules(string format, Container target, StreamAction expected)
    {
        var file = FileWith(Avc());
        var sub = new MediaStream { Type = StreamType.Subtitle, Format = format };
        Assert.Equal(expected, ContainerRules.Plan(sub, new Job(file) { Target = target }, CompatibilityChecker.Check(file)).Action);
    }

    [Fact] public void Turkish_subtitle_encodings()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        const string text = "Şu ığdır çöğüş İ";
        Assert.Equal(text, SubtitleText.Decode(Encoding.GetEncoding(1254).GetBytes(text)));
        Assert.Equal(text, SubtitleText.Decode(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(text, SubtitleText.Decode([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)]));
    }

    [Theory] [InlineData("tr", "tur")] [InlineData("en-US", "eng")] [InlineData("ger", "deu")] [InlineData("Turkish", "tur")] [InlineData("xx1", "")]
    public void Language_codes(string input, string expected) => Assert.Equal(expected, Languages.Normalize(input));

    [Theory]
    [InlineData("The.Movie.2015.1080p.x264.mkv", "The Movie", "2015")] [InlineData("Dizi.S01E02.720p.mkv", "Dizi", "")]
    [InlineData("[Grup] Film Adı (2020).mkv", "Film Adı", "2020")] [InlineData("2012.2009.1080p.mkv", "2012", "2009")]
    public void Video_names(string file, string title, string year) => Assert.Equal((title, year), OnlineMetadata.ParseVideoName(file));

    [Fact] public void Tune_classification()
    {
        Assert.Equal(Tune.Animation, SourceDetector.Classify("[Grup] Seri - 01.mkv", 0.3, 0, 2).Tune);
        Assert.Equal(Tune.Animation, SourceDetector.Classify("a.mkv", 0.7, 0.5, 0.2).Tune);
        Assert.Equal(Tune.Grain, SourceDetector.Classify("a.mkv", 0.1, 0, 5).Tune);
        Assert.Equal(Tune.Film, SourceDetector.Classify("a.mkv", 0.3, 0, 1.5).Tune);
    }

    [Fact] public void Parses_online_results()
    {
        var mb = OnlineMetadata.ParseMusicBrainz(JsonDocument.Parse("""{"recordings":[{"score":98,"title":"T","first-release-date":"1999-01-02","artist-credit":[{"name":"A"},{"name":"B"}],"releases":[{"title":"Alb"}]},{"score":5,"title":"U"}]}""").RootElement);
        Assert.Equal(98, mb[0].Score); Assert.Equal("A, B", mb[0].Tags["artist"]); Assert.Equal("Alb", mb[0].Tags["album"]); Assert.Equal(2, mb.Count);
        var ac = OnlineMetadata.ParseAcoustId(JsonDocument.Parse("""{"status":"ok","results":[{"score":0.91,"recordings":[{"title":"T","artists":[{"name":"A"}],"releasegroups":[{"title":"G"}]}]},{"score":0.2}]}""").RootElement);
        Assert.Equal(91, Assert.Single(ac).Score);
        var tm = OnlineMetadata.ParseTmdb(JsonDocument.Parse("""{"results":[{"media_type":"person","name":"X"},{"media_type":"movie","title":"Yanlış","release_date":"2001-01-01"},{"media_type":"movie","title":"Film","release_date":"2020-05-05"}]}""").RootElement, "Film", "2020");
        Assert.Equal(100, tm[0].Score); Assert.Equal("Film", tm[0].Tags["title"]); Assert.Equal(2, tm.Count);
    }

    [Fact] public void Profiles_round_trip()
    {
        var job = new Job(FileWith(Avc()));
        foreach (var p in Enum.GetValues<Profile>().Where(p => p != Profile.TagsOnly))
        {
            Profiles.Apply(job, p);
            Assert.Equal(p, Profiles.Current(job));
        }
        job.Mode = EncodeMode.Always;
        Assert.Null(Profiles.Current(job));
    }

    [Fact] public void Custom_format_copies_what_already_fits_and_leaves_nothing_behind()
    {
        var file = FileWith(Avc(), Aac with { Channels = 6, BitRate = 384_000 });
        var job = new Job(file);
        List<string> Codecs() => FfmpegCommandBuilder.Select(job, CompatibilityChecker.Check(file)).Select(p => p.Plan.Codec).ToList();
        new CustomFormat { Name = "a", Video = VideoCodec.H264, Audio = AudioCodec.Aac }.Apply(job);
        Assert.Equal(["copy", "copy"], Codecs());
        new CustomFormat { Name = "b", Video = VideoCodec.H265, MaxHeight = 720, Crf = 26, AudioKbps = 128 }.Apply(job);
        Assert.Equal(["libx265", "aac"], Codecs());
        Assert.Equal((1280, 720), FfmpegCommandBuilder.OutputSize(Avc(), job, "libx265"));
        Assert.Null(Profiles.Current(job));
        new CustomFormat { Name = "c", Stereo = true }.Apply(job);
        Assert.Equal(["copy", "aac"], Codecs());
        new CustomFormat { Name = "d", MaxHeight = 2160, AudioKbps = 512 }.Apply(job); // büyütmez, boşuna kodlamaz
        Assert.Equal(["copy", "copy"], Codecs());
        // WebM'in kabul etmediği seçim yok sayılır.
        new CustomFormat { Name = "e", Target = Container.WebM, Video = VideoCodec.H265, Audio = AudioCodec.Mp3, Crf = 27 }.Apply(job);
        Assert.Equal(["libvpx-vp9", "libopus"], Codecs());
        Profiles.Apply(job, Profile.QuickFix);
        Assert.Equal((Job.DefaultCrf, VideoCodec.Auto, 0, (string?)null), (job.Crf, job.Video, job.MaxHeight, job.CustomName));
    }

    [Fact] public void Four_k_h264_is_limited_to_level_41()
    {
        var job = new Job(FileWith(Avc(3840, 2160)));
        Assert.Equal((1920, 1080), FfmpegCommandBuilder.OutputSize(Avc(3840, 2160), job, "libx264"));
        Assert.Equal((3840, 2160), FfmpegCommandBuilder.OutputSize(Avc(3840, 2160), job, "libx265"));
        Assert.Equal((1920, 1080), FfmpegCommandBuilder.OutputSize(Avc(), job, "libx264"));
    }

    [Theory]
    [InlineData("{ad}", "a")] [InlineData("{sanatçı} - {başlık}", "AC_DC - Şarkı- Bir")]
    [InlineData(@"{sanatçı}\{albüm}\{no} - {başlık}", @"AC_DC\03 - Şarkı- Bir")]
    [InlineData("{başlık} ({yıl})", "Şarkı- Bir (1999)")] [InlineData("{tür} - {başlık} ({albüm})", "Şarkı- Bir")]
    [InlineData("{ad} - {tür} - {no}", "a - 03")] [InlineData("{ad} [{çözünürlük} {video} {ses}]", "a [1080p H.264 AAC]")]
    [InlineData(@"..\..\{ad}", "a")] [InlineData("{tür}", "a")] [InlineData("{fps} {bit} {kanal}", "23.976fps 8bit 2.0")] [InlineData("con", "_con")] [InlineData("{AD}.{format}", "a.MP4")]
    public void Output_names(string template, string expected)
    {
        var job = new Job(FileWith(Avc()));
        foreach (var (k, v) in new[] { ("title", "Şarkı: Bir"), ("artist", "AC/DC"), ("track", "3/12"), ("date", "1999-05-01") }) job.Tags[k] = v;
        Assert.Null(OutputName.Validate(template));
        Assert.Equal(expected, OutputName.Build(job, new(template)));
    }

    [Fact] public void Files_without_tags_use_the_fallback()
    {
        var job = new Job(FileWith(Avc()));
        string Name(string template) => OutputName.Build(job, new(template, "{ad} - {sıra} [{çözünürlük} {bit} {kanal}]"), 3, 12);
        Assert.Equal("a - 03 [1080p 8bit 2.0]", Name("{sanatçı} - {başlık}"));
        job.Tags["artist"] = "S"; Assert.Equal("a - 03 [1080p 8bit 2.0]", Name("{sanatçı} - {başlık}")); // başlık şart
        Assert.Equal("S", Name("{sanatçı} - {albüm}"));
        job.Tags["title"] = "B"; Assert.Equal("S - B", Name("%artist% - %TITLE%"));
        Assert.Equal("%50 a", Name("%50 {ad}"));
    }

    [Theory] [InlineData("")] [InlineData("{olmayan}")] [InlineData("{ad")] [InlineData("a:b")] [InlineData(@"{crc}\{ad}")]
    public void Invalid_output_names(string template) => Assert.NotNull(OutputName.Validate(template));

    [Fact] public void Recommends_the_least_work()
    {
        static Profile? For(MediaFile f) => Profiles.Recommend(f, CompatibilityChecker.Check(f));
        Assert.Null(For(FileWith(Avc())));
        Assert.Equal(Profile.QuickFix, For(FileWith(Avc(), container: "Matroska")));
        Assert.Equal(Profile.PlayAnywhere, For(FileWith(Avc() with { BitDepth = 10 })));
        Assert.Equal(Profile.PlayAnywhere, For(FileWith(Avc(), Aac with { Format = "DTS" })));
        Assert.Equal(Profile.TagsOnly, For(new MediaFile { Path = "a.mp3", Streams = [Aac] }));
    }

    [Fact] public void Summary_tells_what_will_happen()
    {
        var pgs = new MediaStream { Type = StreamType.Subtitle, Format = "PGS", Index = 2 };
        var file = new MediaFile { Path = "a.mkv", ContainerFormat = "Matroska", Streams = [Avc() with { BitDepth = 10 }, Aac, pgs] };
        var job = new Job(file);
        Assert.Equal(new JobSummary(2, 0, 0, 1, false), JobSummary.Of(job));
        Profiles.Apply(job, Profile.PlayAnywhere);
        Assert.Equal(new JobSummary(1, 0, 1, 1, true), JobSummary.Of(job));
        foreach (var c in job.Choices) c.Selected = false;
        Assert.Equal("Taşınacak akış seçilmedi", JobSummary.Of(job).ToString());
    }

    [Fact] public void Burned_subtitle_is_not_reported_as_dropped()
    {
        var srt = new MediaStream { Type = StreamType.Subtitle, Format = "SubRip", Index = 2 };
        var job = new Job(new MediaFile { Path = "a.mkv", ContainerFormat = "Matroska", Streams = [Avc(), Aac, srt] }) { BurnSubtitle = srt };
        job.Choices[2].Selected = false;
        Assert.Equal(new JobSummary(1, 0, 1, 0, true, true), JobSummary.Of(job));
        Assert.Contains("görüntüye gömülür", JobSummary.Of(job).ToString());
        job.Target = Container.M4a;
        Assert.False(JobSummary.Of(job).Burns);
    }
}
