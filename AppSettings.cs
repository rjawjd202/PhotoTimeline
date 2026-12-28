using System.IO;
using System.Text.Json;

namespace PhotoTimeline;

internal sealed class AppSettings
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhotoTimeline");

    // 지도를 켜면 사진 위치 주변의 지도 요청이 외부 서버로 나간다. 사용자가 켜기 전에는 false
    public bool MapEnabled { get; set; }

    public static AppSettings Load(string folder)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(PathIn(folder))) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public bool TrySave(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(PathIn(folder), JsonSerializer.Serialize(this));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string PathIn(string folder) => Path.Combine(folder, "settings.json");
}
