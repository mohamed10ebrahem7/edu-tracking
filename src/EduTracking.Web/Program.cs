using System.Threading.RateLimiting;
using EduTracking.Application;
using EduTracking.Application.Accounts;
using EduTracking.Infrastructure;
using EduTracking.Infrastructure.Persistence;
using EduTracking.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Composition root: the only place that wires every layer together.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Self-service sign-up: switched on/off and limited per IP address from the "Registration" section.
builder.Services.Configure<RegistrationOptions>(builder.Configuration.GetSection(RegistrationOptions.Section));
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddPolicy(RegistrationLimits.Policy, context =>
    {
        var registration = builder.Configuration.GetSection(RegistrationOptions.Section).Get<RegistrationOptions>() ?? new();
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, registration.PermitLimit),
                Window = TimeSpan.FromMinutes(Math.Max(1, registration.WindowMinutes)),
                QueueLimit = 0
            });
    });
});

// Arabic by default, English second: see AppCultures. Labels and validation messages are
// translated through the same Text.T lookup as the rest of the UI.
builder.Services.AddLocalization();
// Write Arabic as text, not as &#x...; escapes, so pages stay readable and small.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.Add<RequirePasswordChangeFilter>();
        LocalizedMetadata.Configure(options);
    })
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, _) => new TextLocalizer());

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
app.UseRequestLocalization(AppCultures.Options(app.Configuration));
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    await DbInitializer.SeedAsync(scope.ServiceProvider);
}

app.Run();

// Lets the integration tests host the app with WebApplicationFactory.
public partial class Program;
