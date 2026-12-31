using System.Runtime.CompilerServices;
using NebulaFastVideoEncoder.Core;

namespace NebulaFastVideoEncoder.Tests;

public sealed class DataFolderTests : MediaTest
{
    /// <summary>Testler kullanıcının gerçek ayarlarına ve FFmpeg'ine dokunmaz.</summary>
    [ModuleInitializer]
    internal static void UseTestFolder() => Environment.SetEnvironmentVariable("NEBULA_DATA", Path.Combine(Path.GetTempPath(), "nebula-tests"));

    [Fact] public void Tests_do_not_use_the_real_settings() => Assert.StartsWith(Path.GetTempPath(), Settings.Folder);

    [Fact]
    public void Ffmpeg_moves_to_the_user_folder()
    {
        string from = P("old"), to = P("new");
        Directory.CreateDirectory(from);
        File.WriteAllText(Path.Combine(from, "ffmpeg.exe"), "x");
        File.WriteAllText(Path.Combine(from, "LICENSE.txt"), "y");
        using (File.Open(Path.Combine(from, "ffmpeg.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal(from, Settings.MoveFfmpeg(from, to)); // kullanılırken yerinde kalır
        Assert.Equal(to, Settings.MoveFfmpeg(from, to));
        Assert.Equal("x", File.ReadAllText(Path.Combine(to, "ffmpeg.exe")));
        Assert.True(File.Exists(Path.Combine(to, "LICENSE.txt")));
        Assert.False(Directory.Exists(from));
    }
}
