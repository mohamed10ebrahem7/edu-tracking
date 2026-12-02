using System.Text.RegularExpressions;
using EduTracking.Application.Localization;

namespace EduTracking.IntegrationTests;

/// <summary>
/// Every text the code marks for translation must have Arabic, with the same {0} placeholders.
/// Keys are the English text in T("..."), N("..."), [Display(Name = "...")] and validation
/// messages, read straight from the source so a new string cannot slip through untranslated.
/// </summary>
public partial class TranslationCoverageTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "EduTracking.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    public static IEnumerable<(string Key, string File)> SourceKeys()
    {
        var files = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs") || f.EndsWith(".cshtml"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"));

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Call().Matches(text))
            {
                yield return (Unescape(m.Groups[1].Value), Path.GetRelativePath(Root, file));
            }

            foreach (Match m in AttributeText().Matches(text))
            {
                yield return (Unescape(m.Groups[1].Value), Path.GetRelativePath(Root, file));
            }
        }
    }

    private static string Unescape(string literal) => literal.Replace("\\\"", "\"").Replace("\\\\", "\\");

    [Fact]
    public void Every_marked_text_has_an_arabic_translation()
    {
        var missing = SourceKeys()
            .Where(k => Text.Arabic(k.Key) is null)
            .Select(k => $"{k.Key}    ({k.File})")
            .Distinct()
            .ToList();

        Assert.True(missing.Count == 0,
            $"{missing.Count} texts have no Arabic (add them with tools/i18n.py):\n  " + string.Join("\n  ", missing.Take(200)));
    }

    /// <summary>Resource names are case-insensitive, so "My classes" and "My Classes" would share one translation.</summary>
    [Fact]
    public void No_two_texts_differ_only_in_case()
    {
        var clashes = SourceKeys()
            .Select(k => k.Key)
            .Distinct()
            .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => string.Join(" / ", g))
            .ToList();

        Assert.True(clashes.Count == 0, "Use one spelling for each text:\n  " + string.Join("\n  ", clashes));
    }

    [Fact]
    public void Translations_keep_the_same_placeholders()
    {
        var wrong = SourceKeys()
            .Select(k => k.Key)
            .Distinct()
            .Where(k => Text.Arabic(k) is { } ar && !Placeholders(k).SetEquals(Placeholders(ar)))
            .ToList();

        Assert.True(wrong.Count == 0, "Placeholders differ:\n  " + string.Join("\n  ", wrong));
    }

    private static HashSet<string> Placeholders(string s) =>
        [.. Placeholder().Matches(s).Select(m => m.Groups[1].Value)];

    [GeneratedRegex("""\b[TN]\(\s*"((?:[^"\\]|\\.)*)"(?=\s*[,)])""")]
    private static partial Regex Call();

    [GeneratedRegex(@"\b(?:Display\(Name|ErrorMessage)\s*=\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex AttributeText();

    [GeneratedRegex(@"\{(\d+)(?::[^}]*)?\}")]
    private static partial Regex Placeholder();
}
