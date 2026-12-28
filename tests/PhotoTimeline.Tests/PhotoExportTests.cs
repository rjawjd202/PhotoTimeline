using System.IO;
using Xunit;

namespace PhotoTimeline.Tests;

public sealed class PhotoExportTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("PhotoTimelineTests").FullName;
    private static readonly DateTime Taken = new(2026, 5, 1, 8, 15, 0);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private PhotoEntry Add(string name, DateTime? taken = null, string? readError = null)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, name);
        return new PhotoEntry(path, taken, null, readError);
    }

    private string[] Names(string? folder = null) =>
        Directory.GetFiles(folder ?? _folder).Select(path => Path.GetFileName(path)!).Order().ToArray();

    [Fact]
    public void Rename_uses_date_and_order()
    {
        var result = PhotoExport.Run([Add("b.jpg", Taken), Add("a.jpg")], null);

        Assert.Equal(["2026-05-01_08-15-00_0001.jpg", "undated_0002.jpg"], Names());
        Assert.Equal(2, result.Changed);
        Assert.All(result.Photos, photo => Assert.True(File.Exists(photo.FilePath)));
    }

    [Fact]
    public void Unreadable_file_is_never_renamed_or_copied()
    {
        PhotoEntry[] timeline = [Add("a.jpg", Taken), Add("notes.txt", readError: "읽을 수 없음"), Add("b.jpg", Taken)];
        var target = Directory.CreateDirectory(Path.Combine(_folder, "out")).FullName;

        var copied = PhotoExport.Run(timeline, target);
        var renamed = PhotoExport.Run(timeline, null);

        string[] expected = ["2026-05-01_08-15-00_0001.jpg", "2026-05-01_08-15-00_0002.jpg"];
        Assert.Equal(expected, Names(target));
        Assert.Equal([.. expected, "notes.txt"], Names());
        Assert.Equal(1, copied.Excluded);
        Assert.Equal(1, renamed.Excluded);
        Assert.Equal(timeline[1], renamed.Photos[1]);
    }

    [Fact]
    public void Existing_file_is_not_overwritten()
    {
        var photo = Add("a.jpg", Taken);
        var existing = Path.Combine(_folder, "2026-05-01_08-15-00_0001.jpg");
        File.WriteAllText(existing, "keep");

        PhotoExport.Run([photo], null);

        Assert.Equal("keep", File.ReadAllText(existing));
        Assert.Equal("a.jpg", File.ReadAllText(Path.Combine(_folder, "2026-05-01_08-15-00_0001_2.jpg")));
    }

    [Fact]
    public void Missing_original_is_reported_and_others_continue()
    {
        var missing = Add("a.jpg", Taken);
        var other = Add("b.jpg", Taken);
        File.Delete(missing.FilePath);

        var result = PhotoExport.Run([missing, other], null);

        Assert.Single(result.Errors);
        Assert.Equal(1, result.Changed);
        Assert.Equal(missing.FilePath, result.Photos[0].FilePath);
        Assert.True(File.Exists(result.Photos[1].FilePath));
    }

    [Fact]
    public void Renaming_again_changes_nothing()
    {
        var first = PhotoExport.Run([Add("a.jpg", Taken)], null);
        var second = PhotoExport.Run(first.Photos, null);

        Assert.Equal(0, second.Changed);
        Assert.Equal(1, second.Unchanged);
    }
}
