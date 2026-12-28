using System.Globalization;
using System.IO;

namespace PhotoTimeline;

internal static class PhotoExport
{
    internal sealed record Result(PhotoEntry[] Photos, int Changed, int Unchanged, List<string> Errors);

    public static Result Run(PhotoEntry[] timeline, string? folder)
    {
        var photos = (PhotoEntry[])timeline.Clone();
        var errors = new List<string>();
        var originalPaths = timeline.Select(photo => photo.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int changed = 0;
        int unchanged = 0;
        int numberWidth = Math.Max(4, timeline.Length.ToString(CultureInfo.InvariantCulture).Length);

        for (int index = 0; index < timeline.Length; index++)
        {
            var photo = timeline[index];
            try
            {
                var directory = folder ?? Path.GetDirectoryName(photo.FilePath)!;
                var stamp = photo.CapturedAt?.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)
                    ?? "undated";
                var sequence = (index + 1).ToString($"D{numberWidth}", CultureInfo.InvariantCulture);
                var stem = $"{stamp}_{sequence}";
                var extension = Path.GetExtension(photo.FilePath);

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

        return new Result(photos, changed, unchanged, errors);
    }
}
