using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PhotoTimeline;

internal static class PhotoImage
{
    // 긴 변이 size 를 넘지 않게 줄이고, 촬영 방향대로 돌린 그림. 열 수 없으면 null
    public static BitmapSource? Load(PhotoEntry photo, int size)
    {
        try
        {
            using var stream = File.Open(photo.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            bool isPortrait = frame.PixelWidth < frame.PixelHeight;
            if (frame.Thumbnail is { } thumbnail)
            {
                // 가로세로가 원본과 다르면 이미 돌려 저장한 미리보기다
                bool isTurned = photo.Orientation >= 5 && thumbnail.PixelWidth != thumbnail.PixelHeight &&
                    thumbnail.PixelWidth < thumbnail.PixelHeight != isPortrait;
                double scale = (double)size / Math.Max(thumbnail.PixelWidth, thumbnail.PixelHeight);
                BitmapSource scaled = scale < 1
                    ? new TransformedBitmap(thumbnail, new ScaleTransform(scale, scale))
                    : thumbnail;
                return Finish(scaled, isTurned ? 1 : photo.Orientation);
            }

            stream.Position = 0;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (isPortrait)
                bitmap.DecodePixelHeight = size;
            else
                bitmap.DecodePixelWidth = size;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            return Finish(bitmap, photo.Orientation);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                   or NotSupportedException or ArgumentException or InvalidOperationException
                                   or FormatException)
        {
            return null;
        }
    }

    private static CachedBitmap Finish(BitmapSource source, int orientation)
    {
        if (Turn(orientation) is { } turn)
            source = new TransformedBitmap(source, turn);

        var cached = new CachedBitmap(source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        cached.Freeze();
        return cached;
    }

    // EXIF Orientation 값에 맞는 회전 · 반전
    private static MatrixTransform? Turn(int orientation) => orientation switch
    {
        2 => new MatrixTransform(-1, 0, 0, 1, 0, 0),
        3 => new MatrixTransform(-1, 0, 0, -1, 0, 0),
        4 => new MatrixTransform(1, 0, 0, -1, 0, 0),
        5 => new MatrixTransform(0, 1, 1, 0, 0, 0),
        6 => new MatrixTransform(0, 1, -1, 0, 0, 0),
        7 => new MatrixTransform(0, -1, -1, 0, 0, 0),
        8 => new MatrixTransform(0, -1, 1, 0, 0, 0),
        _ => null
    };
}
