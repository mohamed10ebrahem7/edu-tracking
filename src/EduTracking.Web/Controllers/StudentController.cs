using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class StudentController : Controller
{
    public IActionResult Index() => View();
}
