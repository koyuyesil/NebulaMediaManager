using System.Net;
using System.Security.Cryptography;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder.Tests;

public sealed class InstallerTests : MediaTest
{
    private sealed class Server(byte[] data, bool ranges, int cutAt = int.MaxValue) : HttpMessageHandler
    {
        public readonly List<long?> Starts = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var start = request.Headers.Range?.Ranges.Single().From;
            Starts.Add(start);
            int from = ranges ? (int)(start ?? 0) : 0;
            return Task.FromResult(new HttpResponseMessage(ranges && start is not null ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
                { Content = new ByteArrayContent(data[from..Math.Min(data.Length, Math.Max(from, cutAt))]) });
        }
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task Interrupted_download_continues(bool ranges)
    {
        var data = RandomNumberGenerator.GetBytes(300_000);
        await Assert.ThrowsAsync<IOException>(() => FfmpegInstaller.DownloadAsync(new(new Server(data, true, 100_000)), "http://x/a", P("a"), data.Length, null, default));
        Assert.Equal(100_000, new FileInfo(P("a")).Length);
        var server = new Server(data, ranges);
        await FfmpegInstaller.DownloadAsync(new(server), "http://x/a", P("a"), data.Length, null, default);
        Assert.Equal(100_000, Assert.Single(server.Starts));
        Assert.Equal(data, File.ReadAllBytes(P("a")));
    }

    [Fact] public async Task Wrong_file_is_deleted()
    {
        File.WriteAllText(P("a"), "bozuk");
        await Assert.ThrowsAsync<InvalidDataException>(() => FfmpegInstaller.VerifyAsync(P("a"), new string('0', 64), default));
        Assert.False(File.Exists(P("a")));
    }

    private static string Source(string path, [System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", path));

    [Fact] public void Script_and_app_use_the_same_ffmpeg()
    {
        string script = Source(@"tools\get-ffmpeg.ps1"), app = Source(@"NebulaFastVideoEncoder.Core\FfmpegInstaller.cs");
        var hash = System.Text.RegularExpressions.Regex.Match(script, "[0-9a-f]{64}").Value;
        Assert.Contains(hash, app); Assert.Contains($"$version = '{FfmpegInstaller.Version}'", script);
    }

    [Fact] public void Every_component_has_its_license_text() => Assert.All(Licenses.All, c => Assert.True(c.Text.Length > 500, c.Name));
}
