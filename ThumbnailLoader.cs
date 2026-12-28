using System.Windows.Media.Imaging;

namespace PhotoTimeline;

// 목록의 작은 사진. 화면에 보이는 행만 요청하고, 행이 사라지면 취소한다. UI 스레드에서만 부른다
internal sealed class ThumbnailLoader(int capacity)
{
    private const int Size = 96;
    private readonly SemaphoreSlim _decoder = new(1);
    private readonly Dictionary<PhotoEntry, BitmapSource?> _cache = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<PhotoEntry> _order = new();

    public bool TryGet(PhotoEntry photo, out BitmapSource? bitmap) => _cache.TryGetValue(photo, out bitmap);

    public async Task<BitmapSource?> LoadAsync(PhotoEntry photo, CancellationToken cancel)
    {
        await _decoder.WaitAsync(cancel);
        try
        {
            if (_cache.TryGetValue(photo, out var cached))
                return cached;

            var bitmap = await Task.Run(() => PhotoImage.Load(photo, Size), cancel);
            if (_order.Count == capacity)
                _cache.Remove(_order.Dequeue());

            _cache.Add(photo, bitmap);
            _order.Enqueue(photo);
            return bitmap;
        }
        finally
        {
            _decoder.Release();
        }
    }
}
