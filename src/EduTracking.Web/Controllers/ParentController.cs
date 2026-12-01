using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

[Authorize(Roles = AppRoles.Parent)]
public class ParentController : Controller
{
    public IActionResult Index() => View();
}
