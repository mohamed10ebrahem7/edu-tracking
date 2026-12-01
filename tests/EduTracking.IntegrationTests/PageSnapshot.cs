using System.Text.RegularExpressions;

namespace EduTracking.IntegrationTests;

/// <summary>
/// Opt-in visual check: when EDUTRACK_SNAPSHOT_DIR is set, pages are saved as standalone
/// HTML files that point at the app's wwwroot, so they can be opened or screenshotted.
/// Does nothing in normal test runs.
/// </summary>
public static partial class PageSnapshot
{
    public static async Task SaveAsync(HttpClient browser, string path, string name)
    {
        var dir = Environment.GetEnvironmentVariable("EDUTRACK_SNAPSHOT_DIR");
        if (string.IsNullOrEmpty(dir))
        {
            return;
        }

        var html = await browser.GetStringAsync(path);
        var wwwroot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "src", "EduTracking.Web", "wwwroot"));
        html = LocalAsset().Replace(html, m => $"{m.Groups[1].Value}=\"file://{wwwroot}/{m.Groups[2].Value}\"");

        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, name + ".html"), html);
    }

    [GeneratedRegex("(href|src)=\"/(?!/)([^\"?]+)(\\?[^\"]*)?\"")]
    private static partial Regex LocalAsset();
}
