using EduTracking.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>Shared helpers for turning application results into MVC responses.</summary>
public abstract class AppController : Controller
{
    public const string SuccessKey = "Success";
    public const string ErrorKey = "Error";

    protected void Flash(Result result, string successMessage)
    {
        if (result.IsSuccess)
            TempData[SuccessKey] = successMessage;
        else
            TempData[ErrorKey] = result.Error!.Message;
    }

    /// <summary>Returns 404 for a missing record, otherwise adds the error to the form and redisplays it.</summary>
    protected IActionResult FormFailure(Error error, object model) =>
        error.Kind == ErrorKind.NotFound
            ? NotFound()
            : AddErrorAndShow(error, model);

    private ViewResult AddErrorAndShow(Error error, object model)
    {
        ModelState.AddModelError(string.Empty, error.Message);
        return View(model);
    }
}
