using System.Globalization;
using System.Xml;

namespace EduTracking.Application.Localization;

/// <summary>
/// Every piece of text a user reads goes through <see cref="T(string)"/>. The key is the
/// English text itself; <c>SharedResource.ar.resx</c> holds the Arabic. A key with no
/// translation falls back to the English, so English needs no resource file of its own.
/// The culture is the request's (set by the localization middleware), so services, view
/// models and views all translate the same way without passing anything around.
/// </summary>
public static class Text
{
    /// <summary>Arabic by English key, case-sensitive ("Open" and "open" can differ).</summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> ArabicTexts = new(LoadArabic);

    /// <summary>
    /// True while the request is in Arabic. Queries may use it directly (for example to pick
    /// Subject.NameAr): EF sends it as a parameter, so one cached query serves both languages.
    /// </summary>
    public static bool IsArabic => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";

    /// <summary>The text in the current UI language.</summary>
    public static string T(string english) =>
        IsArabic && Arabic(english) is { Length: > 0 } translated
            ? translated
            : english;

    /// <summary>A format string ("{0} students") translated, then filled in with the current culture.</summary>
    public static string T(string english, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(english), args);

    /// <summary>The Arabic for <paramref name="english"/>, or null when there is none (used by tests and tools).</summary>
    public static string? Arabic(string english) =>
        ArabicTexts.Value.TryGetValue(english, out var arabic) ? arabic : null;

    /// <summary>
    /// Marks English text that is stored or passed around before it is shown (a status, a
    /// relationship, a time zone city) so tools and tests find it; translate it with T where it is shown.
    /// </summary>
    public static string N(string english) => english;

    private static IReadOnlyDictionary<string, string> LoadArabic()
    {
        using var stream = typeof(Text).Assembly.GetManifestResourceStream("EduTracking.Localization.ar.resx")
            ?? throw new InvalidOperationException("The Arabic texts are not embedded in the assembly.");
        using var reader = XmlReader.Create(stream);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.ReadToFollowing("data"))
        {
            var key = reader.GetAttribute("name");
            if (key is not null && reader.ReadToDescendant("value"))
            {
                texts[key] = reader.ReadElementContentAsString();
            }
        }

        return texts;
    }

    public static bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
}
