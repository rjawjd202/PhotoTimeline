using System.Globalization;
using System.IO;

namespace PhotoTimeline;

internal static class PhotoExport
{
    internal sealed record Result(PhotoEntry[] Photos, int Changed, int Unchanged, int Excluded, List<string> Errors);

    // 촬영 시각과 순번으로 만든 이름. 예: 2026-05-01_09-00-00_0001.jpg
    public static string GetNewName(PhotoEntry photo, int number, int count)
    {
        var stamp = photo.CapturedAt?.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) ?? "undated";
        int width = Math.Max(4, count.ToString(CultureInfo.InvariantCulture).Length);
        var sequence = number.ToString($"D{width}", CultureInfo.InvariantCulture);
        return $"{stamp}_{sequence}{Path.GetExtension(photo.FilePath)}";
    }

    public static Result Run(PhotoEntry[] timeline, string? folder)
    {
        var photos = (PhotoEntry[])timeline.Clone();
        var errors = new List<string>();
        var originalPaths = timeline.Select(photo => photo.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int changed = 0;
        int unchanged = 0;
        // 사진으로 읽지 못한 파일은 건드리지 않는다
        int included = timeline.Count(photo => photo.ReadError is null);
        int number = 0;

        for (int index = 0; index < timeline.Length; index++)
        {
            var photo = timeline[index];
            if (photo.ReadError is not null)
                continue;

            number++;
            try
            {
                var directory = folder ?? Path.GetDirectoryName(photo.FilePath)!;
                var newName = GetNewName(photo, number, included);
                var stem = Path.GetFileNameWithoutExtension(newName);
                var extension = Path.GetExtension(newName);

                for (int collision = 0; ; collision++)
                {
                    var name = collision == 0 ? stem : FormattableString.Invariant($"{stem}_{collision + 1}");
                    var target = Path.Combine(directory, name + extension);
                    if (folder is null && string.Equals(target, photo.FilePath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!File.Exists(photo.FilePath))
                            throw new FileNotFoundException("원본 파일을 찾을 수 없습니다.", photo.FilePath);

                        unchanged++;
                        break;
                    }

                    if (originalPaths.Contains(target) || File.Exists(target) || Directory.Exists(target))
                        continue;

                    // The operations also reject an existing target if it appears after the check.
                    if (folder is null)
                    {
                        File.Move(photo.FilePath, target);
                        photos[index] = photo with { FilePath = target };
                    }
                    else
                    {
                        File.Copy(photo.FilePath, target, overwrite: false);
                    }

                    changed++;
                    break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or System.Security.SecurityException)
            {
                errors.Add($"{photo.FileName} · {ex.Message}");
            }
        }

        return new Result(photos, changed, unchanged, timeline.Length - included, errors);
    }
}
