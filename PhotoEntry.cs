using System.IO;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace PhotoTimeline;

internal sealed record PhotoEntry(string FilePath, DateTime? CapturedAt, GeoLocation? Location, string? ReadError)
{
    public string FileName => Path.GetFileName(FilePath);
    public string CaptureText => CapturedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "촬영 날짜 없음";
    public string LocationText => ReadError ?? (Location is { } gps
        ? FormattableString.Invariant($"{gps.Latitude:F5}, {gps.Longitude:F5}")
        : "GPS 없음");

    public static PhotoEntry Read(string path)
    {
        try
        {
            var metadata = ImageMetadataReader.ReadMetadata(path);
            DateTime? capturedAt = null;
            var exif = metadata.OfType<ExifSubIfdDirectory>().FirstOrDefault();
            if (exif is not null && exif.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var original))
                capturedAt = original;

            var gps = metadata.OfType<GpsDirectory>().FirstOrDefault()?.GetGeoLocation();
            if (gps is not { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 })
                gps = null;

            return new PhotoEntry(path, capturedAt, gps, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ImageProcessingException
                                   or ArgumentException or NotSupportedException or OverflowException)
        {
            return new PhotoEntry(path, null, null, "파일을 읽을 수 없음 · " + ex.Message);
        }
    }
}
