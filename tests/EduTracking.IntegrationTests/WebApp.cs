using System.Net;
using System.Text.RegularExpressions;
using EduTracking.Application.Common;
using EduTracking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EduTracking.IntegrationTests;

/// <summary>
/// The whole web app (controllers, Identity cookies, Razor views) in memory over SQLite.
/// <see cref="Data"/> seeds through the same database the app reads.
/// </summary>
public sealed class WebApp : WebApplicationFactory<Program>
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");

    public WebApp()
    {
        connection.Open();
        Data = new TestApp(connection);
    }

    public TestApp Data { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
            services.AddScoped<ApplicationDbContext>(_ => new SqliteTestDbContext(options));
            services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        });
    }

    /// <summary>A browser-like client: keeps cookies, does not follow redirects.</summary>
    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true
    });

    /// <summary>Signs in through the real login form.</summary>
    public async Task<HttpClient> SignInAsync(string userName, string password = Seed.Password)
    {
        var browser = Browser();
        var response = await browser.PostFormAsync("/Account/Login", "/Account/Login",
            new() { ["UserName"] = userName, ["Password"] = password });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return browser;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            Data.DisposeAsync().AsTask().GetAwaiter().GetResult();
            connection.Dispose();
        }
    }
}

public static partial class BrowserExtensions
{
    /// <summary>Loads <paramref name="formPage"/>, copies its anti-forgery token, and posts the form.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient browser, string formPage, string action,
        Dictionary<string, string> fields)
    {
        var html = await browser.GetStringAsync(formPage);
        var token = TokenPattern().Match(html);
        Assert.True(token.Success, $"No anti-forgery token on {formPage}");
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await browser.PostAsync(action, new FormUrlEncodedContent(fields));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
