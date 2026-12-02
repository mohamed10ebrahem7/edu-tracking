using System.Globalization;
using System.Net;
using EduTracking.Application.Common;
using EduTracking.Application.Localization;
using EduTracking.Domain;
using EduTracking.Web.Infrastructure;

namespace EduTracking.IntegrationTests;

/// <summary>Arabic is the default language; English is one click away and remembered.</summary>
public sealed class LocalizationTests : IDisposable
{
    private readonly WebApp web = new(new() { ["Localization:DefaultCulture"] = "ar" });

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Pages_open_in_arabic_right_to_left_by_default()
    {
        var html = await web.Browser().GetStringAsync("/Account/Login");

        Assert.Contains("lang=\"ar\" dir=\"rtl\"", html);
        Assert.Contains("bootstrap.rtl.min.css", html);
        Assert.Contains("<h1 class=\"h4 mb-1\">تسجيل الدخول</h1>", html);
    }

    [Fact]
    public async Task The_language_switch_moves_to_english_and_is_remembered()
    {
        var browser = web.Browser();

        var switched = await browser.GetAsync($"/Language/Set?culture={AppCultures.English}&returnUrl=%2FAccount%2FLogin");
        Assert.Equal(HttpStatusCode.Redirect, switched.StatusCode);
        Assert.Equal("/Account/Login", switched.Headers.Location!.ToString());

        var html = await browser.GetStringAsync("/Account/Login");
        Assert.Contains("lang=\"en\" dir=\"ltr\"", html);
        Assert.Contains(">Sign in</h1>", html);

        await browser.GetAsync($"/Language/Set?culture={AppCultures.Arabic}&returnUrl=%2FAccount%2FLogin");
        Assert.Contains("dir=\"rtl\"", await browser.GetStringAsync("/Account/Login"));
    }

    [Fact]
    public async Task The_switch_only_returns_to_pages_of_this_site()
    {
        var response = await web.Browser().GetAsync("/Language/Set?culture=en-US&returnUrl=https%3A%2F%2Fevil.example");

        Assert.Equal("/", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Sign_in_and_sign_up_pages_have_no_english_left()
    {
        var browser = web.Browser();
        foreach (var page in new[] { "/Account/Login", "/Account/Register", "/Account/RegisterStudent", "/Account/RegisterParent" })
        {
            await ArabicText.AssertArabicAsync(browser, page);
        }

        await PageSnapshot.SaveAsync(browser, "/Account/RegisterStudent", "ar-register-student");
    }

    [Fact]
    public async Task Validation_messages_are_arabic()
    {
        var response = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login", new() { ["UserName"] = "", ["Password"] = "" });
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("اسم المستخدم مطلوب.", html);
        Assert.Contains("data-val-required=\"كلمة المرور مطلوب.\"", html);
    }

    [Fact]
    public async Task Wrong_password_message_is_arabic()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");

        var response = await web.Browser().PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = "sara.ali", ["Password"] = "wrong-password" });

        Assert.Contains("اسم المستخدم أو كلمة المرور غير صحيحة.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Panel_shell_and_change_password_are_arabic()
    {
        await Seed.StudentAsync(web.Data, "Sara Ali");
        var browser = await web.SignInAsync("sara.ali");

        var home = await browser.GetStringAsync("/Student");
        Assert.Contains("بوابة الطالب", home);
        Assert.Contains("احجز معلمًا", home);
        Assert.Contains("تسجيل الخروج", home);
        await PageSnapshot.SaveAsync(browser, "/Student", "ar-student-shell");

        await ArabicText.AssertArabicAsync(browser, "/Account/ChangePassword", "Sara Ali");
        await ArabicText.AssertArabicAsync(browser, "/Account/AccessDenied", "Sara Ali");
    }

    [Fact]
    public async Task Password_rules_from_sign_up_are_arabic()
    {
        var response = await web.Browser().PostFormAsync("/Account/RegisterStudent", "/Account/RegisterStudent", new()
        {
            ["FullName"] = "سارة علي", ["UserName"] = "sara.new", ["GradeLevel"] = "Grade7", ["TimeZoneId"] = "Africa/Cairo",
            ["Password"] = "alllowercase1", ["ConfirmPassword"] = "alllowercase1"
        });

        Assert.Contains("يجب أن تحتوي كلمة المرور على حرف إنجليزي كبير (A-Z).", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Arabic_uses_gregorian_dates_with_arabic_names_and_western_digits()
    {
        var arabic = AppCultures.CreateArabic();
        var date = new DateTime(2026, 12, 3, 15, 30, 0);

        Assert.Equal("الخميس 3 ديسمبر 2026", date.ToString("dddd d MMMM yyyy", arabic));
        Assert.Equal("12.5", 12.5m.ToString("0.##", arabic));
        Assert.Equal(12.5m, decimal.Parse("12.5", arabic));
    }

    [Fact]
    public void Grade_and_day_labels_follow_the_language()
    {
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = AppCultures.CreateArabic();
            Assert.Equal("الصف 7", Ui.GradeLabel(GradeLevel.Grade7));
            Assert.Equal("الأحد", Ui.DayName(DayOfWeek.Sunday));
            Assert.Equal("القاهرة", Ui.ZoneLabel("Africa/Cairo"));

            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(AppCultures.English);
            Assert.Equal("Grade 7", Ui.GradeLabel(GradeLevel.Grade7));
            Assert.Equal("Sunday", Ui.DayName(DayOfWeek.Sunday));
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }
    }

    [Fact]
    public void Missing_translation_falls_back_to_english()
    {
        Assert.Equal("No such text 123", Text.T("No such text 123"));
    }
}
