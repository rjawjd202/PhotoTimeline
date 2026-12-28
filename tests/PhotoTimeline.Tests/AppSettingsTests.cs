using System.IO;
using Xunit;

namespace PhotoTimeline.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("PhotoTimelineTests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Map_is_off_until_the_user_turns_it_on()
    {
        Assert.False(AppSettings.Load(_folder).MapEnabled);

        Assert.True(new AppSettings { MapEnabled = true }.TrySave(_folder));

        Assert.True(AppSettings.Load(_folder).MapEnabled);
    }

    [Fact]
    public void Map_stays_off_when_turning_it_off_could_not_be_saved()
    {
        new AppSettings { MapEnabled = true }.TrySave(_folder);
        var path = Path.Combine(_folder, "settings.json");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.False(new AppSettings { MapEnabled = false }.TrySave(_folder));
            Assert.False(AppSettings.Load(_folder).MapEnabled);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("null")]
    public void Unreadable_settings_keep_the_map_off(string content)
    {
        File.WriteAllText(Path.Combine(_folder, "settings.json"), content);

        Assert.False(AppSettings.Load(_folder).MapEnabled);
    }
}
