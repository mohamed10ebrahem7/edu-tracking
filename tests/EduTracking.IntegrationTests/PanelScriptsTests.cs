

namespace EduTracking.IntegrationTests;

public sealed class PanelScriptsTests : IDisposable
{
    private readonly WebApp web = new();

    public void Dispose() => web.Dispose();

    [Fact]
    public async Task Panel_forms_load_jquery_before_the_validation_scripts()
    {
        await Seed.UserAsync(web.Data, "Hala Admin", Domain.Identity.AppRoles.Admin);
        var browser = await web.SignInAsync("hala.admin");

        var html = await browser.GetStringAsync("/Admin/CreateStudent");
        await PageSnapshot.SaveAsync(browser, "/Admin/CreateStudent", "admin-create-student");

        var jquery = html.IndexOf("jquery.min.js", StringComparison.Ordinal);
        var validate = html.IndexOf("jquery.validate.min.js", StringComparison.Ordinal);
        Assert.True(validate > 0, "The form should load the validation scripts.");
        Assert.True(jquery > 0 && jquery < validate, "jQuery must load before jquery.validate.");
    }
}
