using System.Diagnostics;
using EduTracking.Application.Dashboard;
using EduTracking.Web.Models;
using EduTracking.Web.Models.Home;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

public class HomeController(IDashboardService dashboard) : AppController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(new DashboardViewModel(await dashboard.GetAsync(cancellationToken)));

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
