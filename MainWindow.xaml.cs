using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

using Path = System.IO.Path;

namespace PhotoTimeline;

public partial class MainWindow : Window
{
    private const string MapHost = "photo-timeline.example";
    private const string MapUrl = "https://" + MapHost + "/index.html";
    private const string BlankUrl = "about:blank";
    private readonly Dictionary<string, PhotoEntry> _photos = new(StringComparer.OrdinalIgnoreCase);
    private PhotoEntry[] _timeline = [];
    private bool _importing;
    private bool _exporting;
    private bool IsBusy => _importing || _exporting;
    private readonly AppSettings _settings = AppSettings.Load(AppSettings.Folder);
    private bool _mapStarted;
    private bool _mapReady;
    private bool _closed;
    private bool _selectingByMouse;
    private int _mapRevision;
    private int _mapPreviewRequest;
    private const int PreviewCacheCapacity = 32;
    private readonly SemaphoreSlim _previewDecoder = new(1);
    private readonly Dictionary<PhotoEntry, PhotoPreview> _previewCache = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<PhotoEntry> _previewOrder = new();
    private readonly ThumbnailLoader _thumbnails = new(capacity: 300);
    private readonly Dictionary<Rectangle, CancellationTokenSource> _thumbnailRequests = [];

    public MainWindow()
    {
        InitializeComponent();
        Loaded += Window_Loaded;
        StateChanged += Window_StateChanged;
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        bool isMaximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = isMaximized ? "\uE923" : "\uE922";
        AutomationProperties.SetName(MaximizeButton, isMaximized ? "이전 크기로 복원" : "최대화");

        // 최대화한 창은 테두리 두께만큼 화면 밖으로 나간다
        Root.Margin = isMaximized ? new Thickness(GetFrameThickness()) : new Thickness();
    }

    private double GetFrameThickness()
    {
        const int SM_CXSIZEFRAME = 32;
        const int SM_CXPADDEDBORDER = 92;
        var dpi = VisualTreeHelper.GetDpi(this);
        uint value = (uint)dpi.PixelsPerInchX;
        return (GetSystemMetricsForDpi(SM_CXSIZEFRAME, value) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, value)) / dpi.DpiScaleX;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        SystemCommands.MinimizeWindow(this);
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        SystemCommands.CloseWindow(this);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        if (_settings.MapEnabled)
            StartMap();
    }

    private void MapOnButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.MapEnabled = true;
        SaveSettings();
        StartMap();
    }

    private void MapOffButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.MapEnabled = false;
        _mapReady = false;
        MapView.CoreWebView2?.Navigate(BlankUrl);
        MapView.Visibility = Visibility.Hidden;
        MapMessage.Visibility = Visibility.Collapsed;
        MapOffButton.Visibility = Visibility.Collapsed;
        MapConsent.Visibility = Visibility.Visible;
        SaveSettings();
    }

    private void SaveSettings()
    {
        if (_settings.TrySave(AppSettings.Folder))
            return;

        if (_settings.MapEnabled)
        {
            MessageBox.Show(this, "지도 설정을 저장하지 못했습니다. 다음에 실행하면 지도를 다시 켜야 합니다.",
                "지도 설정", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        while (MessageBox.Show(this,
                   "지도는 껐지만 설정을 저장하지 못했습니다. 이대로 두면 다음에 실행했을 때 지도가 다시 켜질 수 있습니다.\n\n다시 저장할까요?",
                   "지도 설정", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            if (_settings.TrySave(AppSettings.Folder))
            {
                MessageBox.Show(this, "저장했습니다. 다음에 실행해도 지도는 꺼져 있습니다.",
                    "지도 설정", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
    }

    private void StartMap()
    {
        MapConsent.Visibility = Visibility.Collapsed;
        MapOffButton.Visibility = Visibility.Visible;
        MapMessage.Text = "지도를 불러오는 중…";
        MapMessage.ToolTip = null;
        MapMessage.Visibility = Visibility.Visible;
        if (!_mapStarted)
        {
            _mapStarted = true;
            InitializeMap();
        }
        else
        {
            MapView.CoreWebView2?.Navigate(MapUrl);
        }
    }

    private async void InitializeMap()
    {
        try
        {
            string profile = Path.Combine(AppSettings.Folder, "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            if (_closed)
                return;

            await MapView.EnsureCoreWebView2Async(environment);
            if (_closed)
                return;

            var browser = MapView.CoreWebView2;
            var version = typeof(App).Assembly.GetName().Version!.ToString(3);
            browser.Settings.UserAgent += $" PhotoTimeline/{version} (+https://github.com/rjawjd202/PhotoTimeline)";
            browser.Settings.AreHostObjectsAllowed = false;
            browser.WebMessageReceived += MapPreviewRequested;
            browser.NavigationStarting += (_, args) => args.Cancel = args.Uri != BlankUrl && (args.Uri != MapUrl || !_settings.MapEnabled);
            browser.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (args.Uri == "https://www.openstreetmap.org/copyright")
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(args.Uri) { UseShellExecute = true });
            };
            browser.SetVirtualHostNameToFolderMapping(
                MapHost, Path.Combine(AppContext.BaseDirectory, "Map"), CoreWebView2HostResourceAccessKind.Deny);
            browser.NavigationCompleted += async (_, args) =>
            {
                if (_closed || !_settings.MapEnabled || browser.Source != MapUrl)
                    return;

                try
                {
                    if (!args.IsSuccess || await browser.ExecuteScriptAsync("typeof window.showPhotos === 'function'") != "true")
                    {
                        MapMessage.Text = "지도를 불러올 수 없습니다.";
                        return;
                    }

                    if (_closed || !_settings.MapEnabled || browser.Source != MapUrl)
                        return;

                    _mapReady = true;
                    MapMessage.Visibility = Visibility.Collapsed;
                    MapView.Visibility = Visibility.Visible;
                    await RefreshMapAsync();
                    await FocusSelectedPhotoAsync(zoomIn: true);
                }
                catch (Exception ex)
                {
                    ShowMapError(ex);
                }
            };
            // 준비하는 사이에 껐으면 다시 켤 때 연다
            if (_settings.MapEnabled)
                browser.Navigate(MapUrl);
        }
        catch (Exception ex)
        {
            _mapStarted = false;
            ShowMapError(ex);
        }
    }

    private void ShowMapError(Exception error)
    {
        if (_closed || !_settings.MapEnabled)
            return;

        _mapReady = false;
        MapView.Visibility = Visibility.Hidden;
        MapMessage.Visibility = Visibility.Visible;
        MapMessage.Text = error is WebView2RuntimeNotFoundException
            ? "지도를 표시하려면 Microsoft Edge WebView2 Runtime 을 설치한 뒤 앱을 다시 실행하세요."
            : "지도를 불러올 수 없습니다.";
        MapMessage.ToolTip = error.Message;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        MapView.Dispose();
        base.OnClosed(e);
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "사진|*.jpg;*.jpeg;*.heic;*.heif;*.png;*.tif;*.tiff;*.webp;*.avif|모든 파일|*.*"
        };
        if (dialog.ShowDialog(this) == true)
            await ImportAsync(dialog.FileNames);
    }

    private void UpdateFileButtons()
    {
        ImportButton.IsEnabled = !IsBusy;
        ExportButton.IsEnabled = !IsBusy && _timeline.Any(photo => photo.ReadError is null);
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ExportButton.IsEnabled || ExportButton.ContextMenu is not { } menu)
            return;

        menu.PlacementTarget = ExportButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private async void ExportCopy_Click(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _timeline.Length == 0)
            return;

        var dialog = new OpenFolderDialog { Title = "사진을 내보낼 폴더 선택" };
        if (dialog.ShowDialog(this) == true)
            await ExportAsync(dialog.FolderName);
    }

    private async void ExportRename_Click(object sender, RoutedEventArgs e)
    {
        if (IsBusy || _timeline.Length == 0)
            return;

        int excluded = _timeline.Count(photo => photo.ReadError is not null);
        int included = _timeline.Length - excluded;
        var first = _timeline.First(photo => photo.ReadError is null);
        var message = $"사진 {included}장의 원본 파일 이름을 변경할까요?\n\n" +
                      $"예: {first.FileName} → {PhotoExport.GetNewName(first, 1, included)}\n\n" +
                      "사본을 만들지 않고 원본의 이름을 바로 바꿉니다. 앱에서 되돌릴 수 없고, 일부만 변경될 수도 있습니다.\n" +
                      "원본을 그대로 두려면 [아니요]를 누르고 '폴더로 복사'를 쓰세요.";
        if (excluded > 0)
            message += $"\n\n읽지 못한 파일 {excluded}개는 변경하지 않습니다.";

        var choice = MessageBox.Show(this,
            message,
            "원본 이름 변경", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (choice == MessageBoxResult.Yes)
            await ExportAsync(null);
    }

    private async Task ExportAsync(string? folder)
    {
        var snapshot = _timeline;
        _exporting = true;
        UpdateFileButtons();
        StatusText.Text = folder is null ? "원본 이름을 변경하는 중…" : "사진을 복사하는 중…";
        StatusText.ToolTip = null;
        try
        {
            var result = await Task.Run(() => PhotoExport.Run(snapshot, folder));
            if (folder is null && result.Changed > 0)
            {
                var selectedIndex = Timeline.SelectedIndex;
                _photos.Clear();
                foreach (var photo in result.Photos)
                    _photos.Add(photo.FilePath, photo);

                _timeline = result.Photos;
                Timeline.ItemsSource = _timeline;
                await RefreshMapAsync();
                Timeline.SelectedIndex = selectedIndex;
            }

            StatusText.Text = (folder is null ? $"이름 변경 {result.Changed}장 · 기존 이름 {result.Unchanged}장"
                                             : $"복사 {result.Changed}장") + $" · 실패 {result.Errors.Count}장";
            if (result.Excluded > 0)
                StatusText.Text += $" · 읽지 못해 제외 {result.Excluded}개";
            if (result.Errors.Count > 0)
                StatusText.ToolTip = string.Join(Environment.NewLine, result.Errors.Take(10));
        }
        finally
        {
            _exporting = false;
            UpdateFileButtons();
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_exporting)
            e.Cancel = true;
    }

    private void Timeline_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = !IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Timeline_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            await ImportAsync(files);
    }

    private async Task ImportAsync(string[] paths)
    {
        if (IsBusy)
            return;

        string[] incoming = paths.Where(path => !_photos.ContainsKey(path) && !Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (incoming.Length == 0)
            return;

        _importing = true;
        UpdateFileButtons();
        StatusText.ToolTip = null;
        StatusText.Text = $"사진 {incoming.Length}개를 읽는 중…";
        try
        {
            var entries = await Task.Run(() => incoming.Select(PhotoEntry.Read).ToArray());
            if (_closed)
                return;

            foreach (var entry in entries)
                _photos[entry.FilePath] = entry;

            _timeline = _photos.Values
                .OrderBy(photo => photo.CapturedAt is null)
                .ThenBy(photo => photo.CapturedAt)
                .ThenBy(photo => photo.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Timeline.ItemsSource = _timeline;
            StatusText.Text = $"사진 {_timeline.Length}개 · 촬영 날짜 {_timeline.Count(photo => photo.CapturedAt.HasValue)}개" +
                              $" · GPS {_timeline.Count(photo => photo.Location is not null)}개" +
                              $" · 읽기 실패 {_timeline.Count(photo => photo.ReadError is not null)}개";
            await RefreshMapAsync();
        }
        finally
        {
            _importing = false;
            EmptyHint.Visibility = _timeline.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateFileButtons();
        }
    }

    private Task RefreshMapAsync()
    {
        if (!_mapReady)
            return Task.CompletedTask;

        var points = _timeline.Select((photo, index) => new { photo, index })
            .Where(item => item.photo.Location.HasValue)
            .Select(item => new
            {
                id = item.index,
                lat = item.photo.Location!.Value.Latitude,
                lng = item.photo.Location!.Value.Longitude,
                name = item.photo.FileName,
                time = item.photo.CaptureText,
                dated = item.photo.CapturedAt.HasValue
            });
        return ExecuteMapAsync($"window.showPhotos({JsonSerializer.Serialize(points)}, {++_mapRevision})");
    }

    private async void Timeline_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // 화살표 키로 훑어볼 때는 보고 있던 배율을 유지한다
        bool zoomIn = _selectingByMouse;
        _selectingByMouse = false;
        await FocusSelectedPhotoAsync(zoomIn);
    }

    private async void TimelineItem_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // 이미 선택된 사진을 누르면 SelectionChanged 가 오지 않는다
        if (sender is ListBoxItem { IsSelected: true })
            await FocusSelectedPhotoAsync(zoomIn: true);
        else
            _selectingByMouse = true;
    }

    private async Task FocusSelectedPhotoAsync(bool zoomIn)
    {
        if (_mapReady && Timeline.SelectedItem is PhotoEntry { Location: not null })
            await ExecuteMapAsync($"window.focusPhoto({Timeline.SelectedIndex}, {(zoomIn ? "true" : "false")})");
    }

    private async void Thumbnail_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        await ShowThumbnailAsync((Rectangle)sender);
    }

    private async void Thumbnail_Loaded(object sender, RoutedEventArgs e)
    {
        await ShowThumbnailAsync((Rectangle)sender);
    }

    private void Thumbnail_Unloaded(object sender, RoutedEventArgs e)
    {
        CancelThumbnail((Rectangle)sender);
    }

    private void CancelThumbnail(Rectangle target)
    {
        if (_thumbnailRequests.Remove(target, out var request))
            request.Cancel();
    }

    private async Task ShowThumbnailAsync(Rectangle target)
    {
        // 행은 다른 사진에 다시 쓰이므로 이전 그림을 먼저 지운다
        CancelThumbnail(target);
        target.Fill = null;
        if (_closed || !target.IsLoaded || target.DataContext is not PhotoEntry { ReadError: null } photo)
            return;

        if (!_thumbnails.TryGet(photo, out var bitmap))
        {
            using var request = new CancellationTokenSource();
            _thumbnailRequests[target] = request;
            try
            {
                bitmap = await _thumbnails.LoadAsync(photo, request.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (request.IsCancellationRequested)
                return;

            _thumbnailRequests.Remove(target);
        }

        if (bitmap is not null)
            target.Fill = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
    }

    private async void PhotoPreview_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is not ListBoxItem { DataContext: PhotoEntry photo } row || _previewCache.ContainsKey(photo))
            return;

        bool IsCurrent() => !_closed && row.IsMouseOver && ReferenceEquals(row.DataContext, photo);
        // Use the tooltip's existing hover delay to load the image before it opens.
        await Task.Delay(100);
        if (IsCurrent())
            await GetPreviewAsync(photo, IsCurrent);
    }

    private async void PhotoPreview_Opening(object sender, ToolTipEventArgs e)
    {
        if (sender is not ListBoxItem { DataContext: PhotoEntry photo } row)
            return;

        var preview = new StackPanel { MaxWidth = 240 };
        var loading = new TextBlock { Text = "미리보기 불러오는 중…" };
        preview.Children.Add(loading);
        preview.Children.Add(new TextBlock
        {
            Text = photo.FileName,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0)
        });
        row.ToolTip = preview;

        bool IsCurrent() => !_closed && ReferenceEquals(row.DataContext, photo) &&
            ReferenceEquals(row.ToolTip, preview);

        var bitmap = (await GetPreviewAsync(photo, IsCurrent))?.Bitmap;
        if (!IsCurrent())
            return;

        if (bitmap is null)
        {
            loading.Text = "미리보기를 열 수 없습니다.";
            return;
        }

        preview.Children.RemoveAt(0);
        preview.Children.Insert(0, new Image { Source = bitmap, MaxWidth = 240, MaxHeight = 180 });
    }

    private sealed class PhotoPreview(BitmapSource bitmap)
    {
        private Task<string>? _mapData;
        public BitmapSource Bitmap { get; } = bitmap;

        public Task<string> GetMapDataAsync() => _mapData ??= Task.Run(() => EncodePreview(Bitmap));
    }

    private async Task<PhotoPreview?> GetPreviewAsync(PhotoEntry photo, Func<bool> isCurrent)
    {
        if (_previewCache.TryGetValue(photo, out var cached))
            return cached;

        await _previewDecoder.WaitAsync();
        try
        {
            if (!isCurrent())
                return null;
            if (_previewCache.TryGetValue(photo, out cached))
                return cached;

            var bitmap = await Task.Run(() => PhotoImage.Load(photo, 240));
            if (bitmap is null)
                return null;

            var preview = new PhotoPreview(bitmap);
            if (_previewOrder.Count == PreviewCacheCapacity)
                _previewCache.Remove(_previewOrder.Dequeue());

            _previewCache.Add(photo, preview);
            _previewOrder.Enqueue(photo);
            return preview;
        }
        finally
        {
            _previewDecoder.Release();
        }
    }

    private async void MapPreviewRequested(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!_mapReady || e.Source != MapUrl)
            return;

        using var request = JsonDocument.Parse(e.WebMessageAsJson);
        var message = request.RootElement;
        if (message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty("revision", out var revision) ||
            revision.ValueKind != JsonValueKind.Number || !revision.TryGetInt32(out int version) ||
            version != _mapRevision ||
            !message.TryGetProperty("id", out var index) ||
            index.ValueKind != JsonValueKind.Number || !index.TryGetInt32(out int id) ||
            id < 0 || id >= _timeline.Length || _timeline[id].Location is null)
            return;

        int requestId = ++_mapPreviewRequest;
        bool IsCurrent() => !_closed && _mapReady && version == _mapRevision && requestId == _mapPreviewRequest;
        var preview = await GetPreviewAsync(_timeline[id], IsCurrent);
        if (!IsCurrent())
            return;

        var dataUrl = preview is null ? null : await preview.GetMapDataAsync();
        if (IsCurrent())
            await ExecuteMapAsync($"window.showPreview({version}, {id}, {JsonSerializer.Serialize(dataUrl)})");
    }

    private static string EncodePreview(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return "data:image/png;base64," + Convert.ToBase64String(output.GetBuffer(), 0, (int)output.Length);
    }

    private void PhotoPreview_Closing(object sender, ToolTipEventArgs e)
    {
        if (sender is ListBoxItem row)
            row.ClearValue(ToolTipProperty);
    }

    private async Task ExecuteMapAsync(string script)
    {
        try
        {
            await MapView.ExecuteScriptAsync(script);
        }
        catch (Exception ex)
        {
            ShowMapError(ex);
        }
    }
}
