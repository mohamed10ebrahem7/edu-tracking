using System.Globalization;
using EduTracking.Application.Localization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;

namespace EduTracking.Web.Infrastructure;

/// <summary>
/// The two languages of the site: Arabic (the default, right to left) and English.
/// <c>Localization:DefaultCulture</c> in appsettings picks the default; a visitor's choice is
/// kept in the standard culture cookie. Browser language is ignored on purpose, so everyone
/// starts in Arabic.
/// </summary>
public static class AppCultures
{
    public const string Arabic = "ar-EG";
    public const string English = "en-US";

    /// <summary>
    /// Arabic texts and month/day names on the Gregorian calendar, but Western digits and a
    /// "." decimal point, so number inputs, prices and posted forms read the same in both languages.
    /// </summary>
    public static CultureInfo CreateArabic()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(Arabic).Clone();
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        culture.NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        return culture;
    }

    public static IReadOnlyList<CultureInfo> All { get; } = [CreateArabic(), new CultureInfo(English)];

    public static bool IsSupported(string? name) => All.Any(c => c.Name == name);

    public static RequestLocalizationOptions Options(IConfiguration configuration)
    {
        var configured = configuration["Localization:DefaultCulture"];
        var fallback = All.FirstOrDefault(c => c.Name == configured || c.TwoLetterISOLanguageName == configured) ?? All[0];

        var options = new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(fallback, fallback),
            SupportedCultures = [.. All],
            SupportedUICultures = [.. All],
            FallBackToParentCultures = true,
            FallBackToParentUICultures = true
        };
        options.RequestCultureProviders =
        [
            new QueryStringRequestCultureProvider(),
            new CookieRequestCultureProvider()
        ];
        return options;
    }
}

/// <summary>Lets [Display] names and validation messages use the same translations as everything else.</summary>
public sealed class TextLocalizer : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, Text.T(name), Text.Arabic(name) is null);

    public LocalizedString this[string name, params object[] arguments] =>
        new(name, Text.T(name, arguments), Text.Arabic(name) is null);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
