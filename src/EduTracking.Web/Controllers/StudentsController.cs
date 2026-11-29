using EduTracking.Application.Common;
using EduTracking.Application.Students;
using EduTracking.Web.Models.Students;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

public class StudentsController(IStudentService students) : AppController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await students.ListAsync(cancellationToken));

    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var result = await students.GetDetailsAsync(id, cancellationToken);
        return result.IsSuccess ? View(result.Value) : NotFound();
    }

    public IActionResult Create() => View(new StudentFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await students.RegisterAsync(
            new RegisterStudentCommand(model.FirstName, model.LastName, model.Email), cancellationToken);
        if (!result.IsSuccess)
            return FormFailure(result.Error!, model);

        TempData[SuccessKey] = "Student registered.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await students.GetDetailsAsync(id, cancellationToken);
        if (!result.IsSuccess)
            return NotFound();

        var s = result.Value;
        return View(new StudentFormViewModel { Id = s.Id, FirstName = s.FirstName, LastName = s.LastName, Email = s.Email });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, StudentFormViewModel model, CancellationToken cancellationToken)
    {
        model.Id = id;
        if (!ModelState.IsValid)
            return View(model);

        var result = await students.UpdateAsync(
            new UpdateStudentCommand(id, model.FirstName, model.LastName, model.Email), cancellationToken);
        if (!result.IsSuccess)
            return FormFailure(result.Error!, model);

        TempData[SuccessKey] = "Student updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken) =>
        Respond(await students.DeactivateAsync(id, cancellationToken), id, "Student deactivated.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken) =>
        Respond(await students.ReactivateAsync(id, cancellationToken), id, "Student reactivated.");

    private IActionResult Respond(Result result, Guid id, string successMessage)
    {
        if (result.Error?.Kind == ErrorKind.NotFound)
            return NotFound();

        Flash(result, successMessage);
        return RedirectToAction(nameof(Details), new { id });
    }
}
