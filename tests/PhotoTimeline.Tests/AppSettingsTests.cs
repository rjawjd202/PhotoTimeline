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
