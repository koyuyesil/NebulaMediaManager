using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NebulaMediaManager.Core;
using static NebulaMediaManager.Core.Loc;

namespace NebulaMediaManager.Tests;

public sealed class LabelTests : SampleTest
{
    [Theory]
    [InlineData("video.mp4", true, true)] [InlineData("video.m4v", true, true)]
    [InlineData("video.mkv", true, false)] [InlineData("video.mov", true, false)] // aynı video, tarayıcının açmadığı taşıyıcı
    [InlineData("video.webm", false, true)] [InlineData("10bit-altyazili.mkv", false, false)] [InlineData("video.avi", false, false)]
    [InlineData("ses.mp3", false, true)] [InlineData("ses.m4a", false, true)] [InlineData("ses.opus", false, true)] [InlineData("ses.mka", false, false)]
    public async Task Dxva_and_web(string name, bool dxva, bool web)
    {
        var c = CompatibilityChecker.Check(await MediaAnalyzer.AnalyzeAsync(Sample(name)));
        Assert.Equal((dxva, web), (c.Dxva, c.Web));
    }

    [Fact] public void Video_details_decide_the_labels()
    {
        var avc = new MediaStream { Type = StreamType.Video, Format = "AVC", Profile = "High", Level = 4.1, BitDepth = 8, Chroma = "4:2:0", Width = 1920, Height = 1080, Fps = 24, Refs = 4 };
        (bool, bool) For(MediaStream v, string audio = "AAC") => CompatibilityChecker.Check(new MediaFile
            { Path = "a.mp4", ContainerFormat = "MPEG-4", Streams = [v, new() { Type = StreamType.Audio, Format = audio }] }) is var c ? (c.Dxva, c.Web) : default;
        Assert.Equal((true, true), For(avc));
        Assert.Equal((true, false), For(avc with { Interlaced = true }));
        Assert.Equal((false, true), For(avc with { Level = 5.1 }));                  // oynatıcı etikete bakıp DXVA'yı kapatabilir
        Assert.Equal((false, true), For(avc with { Width = 3840, Height = 2160 }));
        Assert.Equal((false, false), For(avc with { BitDepth = 10, Profile = "High 10" }));
        Assert.Equal((false, false), For(avc with { Format = "HEVC" }));
        Assert.Equal((true, false), For(avc, "AC-3"));
    }
}

public sealed class GpuTests : SampleTest
{
    private static GpuSupport Card(string suffix) => new("Test", new Dictionary<VideoCodec, string>
        { [VideoCodec.H264] = "h264" + suffix, [VideoCodec.H265] = "hevc" + suffix, [VideoCodec.Av1] = "av1" + suffix });

    [Theory] [InlineData("_nvenc")] [InlineData("_qsv")] [InlineData("_amf")]
    public async Task Ffmpeg_accepts_the_options(string suffix)
    {
        foreach (var encoder in new[] { "h264", "hevc", "av1" }.Concat(suffix == "_qsv" ? ["vp9"] : []).Select(c => c + suffix))
            foreach (var preset in new[] { "veryfast", "fast", "medium", "slow", "slower" })
            {
                // Kart yoksa kodlayıcı açılmaz, ama yanlış seçenek ondan önce ayrı bir hatayla reddedilir.
                bool tenBit = preset == "slow" && !encoder.StartsWith("h264");
                var log = (await Ffmpeg.CaptureAsync(["-loglevel", "warning", "-f", "lavfi", "-i", "testsrc2=s=640x360:r=24", "-frames:v", "2",
                    "-c:v:0", encoder, .. GpuEncoder.Arguments("v:0", encoder, 28, preset, tenBit), "-f", "null", "-"])).Log;
                Assert.DoesNotMatch("(?i)option not found|unrecognized option|unable to parse|error (setting|applying|parsing)|undefined constant|out of range|unknown encoder|has not been used|incompatible pixel", log);
            }
    }

    [Fact] public async Task Card_is_used_only_for_what_it_supports()
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("video.mkv"))) { Gpu = Card("_nvenc"), Mode = EncodeMode.OnlyIfContainerRequires };
        Assert.False(JobSummary.Of(job).OnGpu); // kopyalanan video için gerekmez
        job.Mode = EncodeMode.Always;
        Assert.True(JobSummary.Of(job).OnGpu);
        Assert.Contains("h264_nvenc", FfmpegCommandBuilder.Build(job, "a.mp4"));
        Assert.Equal("video [180p H.264 8bit]", OutputName.Build(job, new("{ad} [{res} {video} {bit}]")));
        job.Target = Container.WebM;
        Assert.False(JobSummary.Of(job).OnGpu); // bu kart VP9 kodlamaz
        Assert.Contains("libvpx-vp9", FfmpegCommandBuilder.Build(job, "a.webm"));
    }

    [Fact] public async Task Falls_back_to_the_processor()
    {
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("video.mkv"))) { Gpu = Card("_olmayan_nvenc"), Mode = EncodeMode.Always };
        var o = await MediaAnalyzer.AnalyzeAsync(await JobRunner.RunAsync(job, _dir, false));
        Assert.Equal("AVC", o.Video!.Format); Assert.Null(job.Gpu);
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact] public async Task Detection_returns_only_working_encoders()
    {
        var gpu = await GpuEncoder.DetectAsync();
        if (gpu is null) return; // bu bilgisayarda video kodlayan kart yok
        var job = new Job(await MediaAnalyzer.AnalyzeAsync(Sample("video.mkv"))) { Gpu = gpu, Mode = EncodeMode.Always };
        await JobRunner.RunAsync(job, _dir, false);
        Assert.NotNull(job.Gpu);
    }
}

/// <summary>Dil bütün uygulama için ortaktır; diğer testler Türkçe metin beklediğinden bunlar tek başına çalışır.</summary>
[CollectionDefinition("Dil", DisableParallelization = true)] public sealed class LanguageCollection;

[Collection("Dil")]
public sealed partial class LanguageTests : IDisposable
{
    public LanguageTests() => Loc.Use("tr");
    public void Dispose() => Loc.Use("tr");

    [GeneratedRegex(@"\b[TF]\((\$?)""((?:[^""\\]|\\.)*)""")] private static partial Regex Call();
    [GeneratedRegex(@"\{(\d+)[^{}]*\}")] private static partial Regex Hole();

    private static IEnumerable<string> Files([CallerFilePath] string here = "") => new[] { "NebulaMediaManager", "NebulaMediaManager.Core" }
        .SelectMany(p => Directory.GetFiles(Path.Combine(Path.GetDirectoryName(here)!, "..", p), "*.cs"));

    /// <summary>Koddaki $"{count:0} dosya" → sözlük anahtarı "{0:0} dosya".</summary>
    private static string Key(Match m)
    {
        int n = 0;
        var text = m.Groups[1].Value == "" ? m.Groups[2].Value
            : Regex.Replace(m.Groups[2].Value, @"\{([^{}]*)\}", h => "{" + n++ + Regex.Match(h.Groups[1].Value, @"(?<!:):[^:?]+$").Value + "}");
        return Regex.Unescape(text);
    }

    [Fact] public void Every_text_is_translated()
    {
        foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "lang"), "*.json"))
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
            var keys = Files().SelectMany(File.ReadLines).Where(l => !l.TrimStart().StartsWith("//")).SelectMany(l => Call().Matches(l)).Select(Key)
                .Concat(OutputName.Tokens.Select(t => t.Meaning)).Distinct().ToList();
            Assert.True(keys.Count > 300);
            Assert.Empty(keys.Except(texts.Keys));
            foreach (var (tr, other) in texts)
                Assert.Equal(Hole().Matches(tr).Select(m => m.Value).Order(), Hole().Matches(other).Select(m => m.Value).Order());
        }
    }

    [Fact] public void Switching_changes_texts_plurals_language_names_and_fields()
    {
        int one = 1, two = 2;
        Assert.Equal("Türkçe", System.Globalization.CultureInfo.GetCultureInfo("tur").DisplayName);
        Assert.Equal("2 dosya hazır", F($"{two} dosya hazır"));
        Loc.Use("en");
        Assert.Equal("Turkish", System.Globalization.CultureInfo.GetCultureInfo("tur").DisplayName);
        Assert.Equal("1 file ready", F($"{one} dosya hazır")); Assert.Equal("2 files ready", F($"{two} dosya hazır"));
        Assert.Equal("Settings", T("Ayarlar")); Assert.Equal("Çevrilmemiş", T("Çevrilmemiş"));
        const string saved = @"{sanatçı}\{ad} [{çözünürlük} {crc}] %title%";
        Assert.Equal(@"{artist}\{filename} [{res} {crc}] %title%", OutputName.Localize(saved));
        Assert.Equal(saved, OutputName.Normalize(OutputName.Localize(saved)));
        foreach (var (token, _) in OutputName.Tokens) Assert.Equal(token, OutputName.Normalize(OutputName.Localize(token)));
        Loc.Use("tr");
        Assert.Equal("Ayarlar", T("Ayarlar")); Assert.Equal(saved, OutputName.Localize(saved));
    }
}
