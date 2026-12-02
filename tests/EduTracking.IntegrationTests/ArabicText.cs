using System.Net;
using System.Text.RegularExpressions;

namespace EduTracking.IntegrationTests;

/// <summary>
/// Finds English left on a page rendered in Arabic: any Latin word in visible text or in the
/// attributes people read (placeholders, titles, labels for screen readers). Data a test puts
/// in (usernames, emails) is allowed by passing it in; everything else must be translated.
/// </summary>
public static partial class ArabicText
{
    /// <summary>Latin text that is fine on an Arabic page: the brand, codes and units.</summary>
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        "EduTrack", "UTC", "EGP", "https", "http", "www", "PDF", "CSV"
    };

    public static IReadOnlyList<string> Untranslated(string html, params string[] allowed)
    {
        var page = Hidden().Replace(html, " ");
        var found = new List<string>();

        foreach (Match m in TextNode().Matches(page))
        {
            Check(WebUtility.HtmlDecode(m.Groups[1].Value), allowed, found);
        }

        foreach (Match m in ReadableAttribute().Matches(page))
        {
            var value = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
            Check(WebUtility.HtmlDecode(value), allowed, found);
        }

        return found;
    }

    public static async Task AssertArabicAsync(HttpClient browser, string path, params string[] allowed)
    {
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("dir=\"rtl\"", html);
        var english = Untranslated(html, allowed);
        Assert.True(english.Count == 0, $"English left on {path}:\n  " + string.Join("\n  ", english.Distinct()));
    }

    private static void Check(string text, string[] allowed, List<string> found)
    {
        var rest = text;
        foreach (var a in allowed.Where(a => !string.IsNullOrEmpty(a)).OrderByDescending(a => a.Length))
        {
            rest = rest.Replace(a, " ", StringComparison.Ordinal);
        }

        foreach (Match word in LatinWord().Matches(rest))
        {
            if (!Allowed.Contains(word.Value))
            {
                found.Add($"{word.Value}  (in \"{Squeeze(text)}\")");
            }
        }
    }

    private static string Squeeze(string text)
    {
        var s = Regex.Replace(text, @"\s+", " ").Trim();
        return s.Length > 90 ? s[..90] + "…" : s;
    }

    /// <summary>Scripts, styles, comments, the "English" switch link and anything marked as code or kept left to right.</summary>
    [GeneratedRegex("""<script\b.*?</script>|<style\b.*?</style>|<!--.*?-->|<a\b[^>]*data-language-switch[^>]*>.*?</a>|<(code|kbd)\b.*?</\1>|<[^>]+\bclass="[^"]*\bltr-text\b[^"]*"[^>]*>[^<]*""", RegexOptions.Singleline)]
    private static partial Regex Hidden();

    [GeneratedRegex(">([^<>]+)<")]
    private static partial Regex TextNode();

    [GeneratedRegex(@"\b(placeholder|title|aria-label|alt|data-confirm)=""([^""]*)""|<input\b[^>]*\btype=""(?:submit|button)""[^>]*\bvalue=""([^""]*)""")]
    private static partial Regex ReadableAttribute();

    [GeneratedRegex("[A-Za-z]{2,}")]
    private static partial Regex LatinWord();
}
