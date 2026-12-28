using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace PhotoTimeline.Tests;

public sealed class PhotoImageTests : IDisposable
{
    private const int Width = 320;
    private const int Height = 160;
    private readonly string _folder = Directory.CreateTempSubdirectory("PhotoTimelineTests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // 바르게 보면 왼쪽 위는 빨강, 오른쪽 위는 초록, 왼쪽 아래는 파랑인 가로 그림
    private static char Upright(int x, int y, int width, int height) =>
        y < height / 2 ? (x < width / 2 ? 'R' : 'G') : (x < width / 2 ? 'B' : 'W');

    // 저장된 픽셀 (x, y) 가 바르게 볼 때 놓이는 자리(EXIF 규격)
    private static (int X, int Y) Place(int orientation, int x, int y, int w, int h) => orientation switch
    {
        2 => (w - 1 - x, y),
        3 => (w - 1 - x, h - 1 - y),
        4 => (x, h - 1 - y),
        5 => (y, x),
        6 => (h - 1 - y, x),
        7 => (h - 1 - y, w - 1 - x),
        8 => (y, w - 1 - x),
        _ => (x, y)
    };

    private static BitmapSource Stored(int orientation, int width, int height)
    {
        bool swap = orientation >= 5;
        int w = swap ? height : width, h = swap ? width : height;
        var pixels = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                var (px, py) = Place(orientation, x, y, w, h);
                char color = Upright(px, py, width, height);
                int at = (y * w + x) * 3;
                pixels[at] = (byte)(color is 'R' or 'W' ? 255 : 0);
                pixels[at + 1] = (byte)(color is 'G' or 'W' ? 255 : 0);
                pixels[at + 2] = (byte)(color is 'B' or 'W' ? 255 : 0);
            }
        }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Rgb24, null, pixels, w * 3);
    }

    private PhotoEntry Save(int orientation, BitmapSource? thumbnail)
    {
        var metadata = new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/{ushort=274}", (ushort)orientation);
        var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
        encoder.Frames.Add(BitmapFrame.Create(Stored(orientation, Width, Height), thumbnail, metadata, null));
        var path = Path.Combine(_folder, "photo.jpg");
        using (var stream = File.Create(path))
            encoder.Save(stream);

        using (var stream = File.OpenRead(path))
        {
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            Assert.Equal(thumbnail is not null, frame.Thumbnail is not null);
        }

        return PhotoEntry.Read(path);
    }

    private static string Corners(BitmapSource image)
    {
        var rgb = new FormatConvertedBitmap(image, PixelFormats.Rgb24, null, 0);
        int w = rgb.PixelWidth, h = rgb.PixelHeight;
        var pixels = new byte[w * h * 3];
        rgb.CopyPixels(pixels, w * 3, 0);
        char At(int x, int y)
        {
            int at = (y * w + x) * 3;
            return (pixels[at] > 128, pixels[at + 1] > 128, pixels[at + 2] > 128) switch
            {
                (true, false, false) => 'R',
                (false, true, false) => 'G',
                (false, false, true) => 'B',
                _ => 'W'
            };
        }
        return new string([At(w / 4, h / 4), At(w * 3 / 4, h / 4), At(w / 4, h * 3 / 4), At(w * 3 / 4, h * 3 / 4)]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Preview_is_upright(int orientation)
    {
        foreach (var thumbnail in new[] { null, Stored(orientation, 120, 60) })
        {
            var photo = Save(orientation, thumbnail);
            Assert.Equal(orientation, photo.Orientation);

            var image = PhotoImage.Load(photo, 80)!;

            Assert.Equal("RGBW", Corners(image));
            Assert.Equal((80, 40), (image.PixelWidth, image.PixelHeight));
        }
    }

    [Theory]
    [InlineData(3, 120, 60)]
    [InlineData(6, 120, 60)]
    [InlineData(6, 80, 80)]
    public void Thumbnail_already_upright_is_not_turned_again(int orientation, int width, int height)
    {
        var photo = Save(orientation, Stored(1, width, height));

        Assert.Equal("RGBW", Corners(PhotoImage.Load(photo, 80)!));
    }

    [Fact]
    public void File_that_is_not_an_image_has_no_preview()
    {
        var path = Path.Combine(_folder, "notes.jpg");
        File.WriteAllText(path, "not a photo");

        Assert.Null(PhotoImage.Load(PhotoEntry.Read(path), 80));
    }
}
