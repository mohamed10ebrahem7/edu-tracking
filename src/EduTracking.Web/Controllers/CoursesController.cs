using EduTracking.Application.Common;
using EduTracking.Application.Courses;
using EduTracking.Application.Students;
using EduTracking.Web.Models.Courses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EduTracking.Web.Controllers;

public class CoursesController(ICourseService courses, IStudentService students) : AppController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await courses.ListAsync(cancellationToken));

    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var result = await courses.GetDetailsAsync(id, cancellationToken);
        if (!result.IsSuccess)
            return NotFound();

        var course = result.Value;
        var activeIds = course.Roster.Where(r => r.Status == "Active").Select(r => r.StudentId).ToHashSet();
        var enrollable = (await students.ListAsync(cancellationToken))
            .Where(s => s.IsActive && !activeIds.Contains(s.Id))
            .Select(s => new SelectListItem($"{s.FullName} ({s.Email})", s.Id.ToString()))
            .ToList();

        return View(new CourseDetailsViewModel(course, enrollable));
    }

    public IActionResult Create() => View(new CourseFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourseFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await courses.CreateAsync(
            new CreateCourseCommand(model.Code, model.Title, model.Description, model.Capacity), cancellationToken);
        if (!result.IsSuccess)
            return FormFailure(result.Error!, model);

        TempData[SuccessKey] = "Course created.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await courses.GetDetailsAsync(id, cancellationToken);
        if (!result.IsSuccess)
            return NotFound();

        var c = result.Value;
        return View(new CourseFormViewModel
        {
            Id = c.Id, Code = c.Code, Title = c.Title, Description = c.Description, Capacity = c.Capacity,
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, CourseFormViewModel model, CancellationToken cancellationToken)
    {
        model.Id = id;
        if (!ModelState.IsValid)
            return View(model);

        var result = await courses.UpdateAsync(
            new UpdateCourseCommand(id, model.Title, model.Description, model.Capacity), cancellationToken);
        if (!result.IsSuccess)
            return FormFailure(result.Error!, model);

        TempData[SuccessKey] = "Course updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken) =>
        Respond(await courses.ArchiveAsync(id, cancellationToken), id, "Course archived.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(Guid id, Guid studentId, CancellationToken cancellationToken) =>
        Respond(await courses.EnrollAsync(new EnrollStudentCommand(id, studentId), cancellationToken), id, "Student enrolled.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Progress(Guid id, Guid studentId, int progressPercent, CancellationToken cancellationToken) =>
        Respond(await courses.RecordProgressAsync(new RecordProgressCommand(id, studentId, progressPercent), cancellationToken),
            id, "Progress recorded.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(Guid id, Guid studentId, decimal score, CancellationToken cancellationToken) =>
        Respond(await courses.CompleteAsync(new CompleteEnrollmentCommand(id, studentId, score), cancellationToken),
            id, "Enrollment completed.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid id, Guid studentId, CancellationToken cancellationToken) =>
        Respond(await courses.WithdrawAsync(new WithdrawStudentCommand(id, studentId), cancellationToken),
            id, "Student withdrawn.");

    // A missing course surfaces as a 404 on the redirect; other failures are shown as a message.
    private IActionResult Respond(Result result, Guid id, string successMessage)
    {
        Flash(result, successMessage);
        return RedirectToAction(nameof(Details), new { id });
    }
}
