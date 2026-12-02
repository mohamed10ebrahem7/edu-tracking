using System.Globalization;
using System.Resources;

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
    public const string BaseName = "EduTracking.Application.Localization.SharedResource";

    private static readonly ResourceManager Resources = new(BaseName, typeof(Text).Assembly);

    /// <summary>The text in the current UI language.</summary>
    public static string T(string english) =>
        Resources.GetString(english, CultureInfo.CurrentUICulture) is { Length: > 0 } translated ? translated : english;

    /// <summary>A format string ("{0} students") translated, then filled in with the current culture.</summary>
    public static string T(string english, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(english), args);

    /// <summary>The Arabic for <paramref name="english"/>, or null when there is none (used by tests and tools).</summary>
    public static string? Arabic(string english) =>
        Resources.GetString(english, CultureInfo.GetCultureInfo("ar"));

    /// <summary>
    /// Marks English text that is stored or passed around before it is shown (a status, a
    /// relationship, a time zone city) so tools and tests find it; translate it with T where it is shown.
    /// </summary>
    public static string N(string english) => english;

    public static bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
}
