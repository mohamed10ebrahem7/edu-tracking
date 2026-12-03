using System.Security.Claims;
using EduTracking.Application.Teaching;
using EduTracking.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The teacher panel. Every query and every post is scoped to the signed-in teacher's id,
/// so one teacher can never reach another's class or block.
/// </summary>
[Authorize(Roles = AppRoles.Teacher)]
public class TeacherController(ISender sender) : Controller
{
    public IActionResult Index() => RedirectToAction(nameof(Schedule));

    // ---------- the weekly schedule ----------

    [HttpGet]
    public async Task<IActionResult> Schedule(DateOnly? week)
    {
        return View(await sender.Send(new GetTeacherWeekQuery(TeacherId, week, CurrentUserName)));
    }

    // ---------- classes ----------

    [HttpGet]
    public async Task<IActionResult> Classes()
    {
        return View(await sender.Send(new GetTeacherClassesQuery(TeacherId, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> CreateGroup(DateOnly? date, TimeOnly? start, TimeOnly? end)
    {
        return View("GroupForm", await sender.Send(new GetNewClassFormQuery(TeacherId, date, start, end, CurrentUserName)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGroup(ClassGroupFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayAsync(form);
        }

        var result = await sender.Send(new CreateClassCommand(TeacherId, form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayAsync(form);
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Group), new { id = result.GroupId });
    }

    [HttpGet]
    public async Task<IActionResult> EditGroup(int id)
    {
        var form = await sender.Send(new GetClassForEditQuery(TeacherId, id, CurrentUserName));
        if (form is null)
        {
            return NotFound();
        }

        return View("GroupForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditGroup(ClassGroupFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayAsync(form);
        }

        var result = await sender.Send(new UpdateClassCommand(TeacherId, form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayAsync(form);
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Group), new { id = form.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Group(int id)
    {
        var detail = await sender.Send(new GetClassGroupDetailQuery(TeacherId, id, CurrentUserName));
        if (detail is null)
        {
            return NotFound();
        }

        return View(detail);
    }

    // ---------- join requests and members ----------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRequest(long id, int groupId)
    {
        Report(await sender.Send(new ApproveJoinRequestCommand(TeacherId, id, TeacherId)));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAll(int groupId)
    {
        Report(await sender.Send(new ApproveAllRequestsCommand(TeacherId, groupId, TeacherId)));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineRequest(long id, int groupId, string? message)
    {
        Report(await sender.Send(new DeclineJoinRequestCommand(TeacherId, id, message, TeacherId)));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int id, Guid studentId)
    {
        Report(await sender.Send(new RemoveMemberCommand(TeacherId, id, studentId, TeacherId)));
        return RedirectToAction(nameof(Group), new { id });
    }

    /// <summary>Closes one meeting of a class, which turns that block grey on the schedule.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseOccurrence(long id, byte[]? rowVersion, DateOnly? week, int? groupId)
    {
        Report(await sender.Send(new CloseOccurrenceCommand(TeacherId, id, rowVersion)));

        return groupId is { } group and > 0
            ? RedirectToAction(nameof(Group), new { id = group })
            : RedirectToAction(nameof(Schedule), new { week });
    }

    // ---------- one meeting ----------

    [HttpGet]
    public async Task<IActionResult> Meeting(long id)
    {
        var meeting = await sender.Send(new GetMeetingQuery(TeacherId, id, CurrentUserName));
        return meeting is null ? NotFound() : View(meeting);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMeetingLink(long id, string? meetingUrl)
    {
        Report(await sender.Send(new SetMeetingLinkCommand(TeacherId, id, meetingUrl)));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelMeeting(long id, string? reason)
    {
        Report(await sender.Send(new CancelMeetingCommand(TeacherId, id, reason)));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAttendance(long id, List<AttendanceInput> rows)
    {
        Report(await sender.Send(new SaveAttendanceCommand(TeacherId, id, rows)));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReport(long id, string? topicsCovered, string? homework)
    {
        Report(await sender.Send(new SaveSessionReportCommand(TeacherId, id, topicsCovered, homework)));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    // ---------- students ----------

    [HttpGet]
    public async Task<IActionResult> Students(string? search)
    {
        return View(await sender.Send(new GetTeacherStudentsQuery(TeacherId, CurrentUserName, search)));
    }

    [HttpGet]
    public async Task<IActionResult> Student(Guid id)
    {
        var model = await sender.Send(new GetTeacherStudentQuery(TeacherId, id, CurrentUserName));
        return model is null ? NotFound() : View(model);
    }

    // ---------- exams ----------

    [HttpGet]
    public async Task<IActionResult> Exams()
    {
        return View(await sender.Send(new GetTeacherExamsQuery(TeacherId, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> CreateExam()
    {
        return View("ExamForm", await sender.Send(new GetNewExamFormQuery(TeacherId, CurrentUserName)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateExam(ExamFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("ExamForm", await sender.Send(new FillExamFormQuery(TeacherId, form, CurrentUserName)));
        }

        var result = await sender.Send(new CreateExamCommand(TeacherId, form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("ExamForm", await sender.Send(new FillExamFormQuery(TeacherId, form, CurrentUserName)));
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Exams));
    }

    [HttpGet]
    public async Task<IActionResult> EditExam(int id)
    {
        var form = await sender.Send(new GetExamForEditQuery(TeacherId, id, CurrentUserName));
        return form is null ? NotFound() : View("ExamForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditExam(ExamFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("ExamForm", await sender.Send(new FillExamFormQuery(TeacherId, form, CurrentUserName)));
        }

        var result = await sender.Send(new UpdateExamCommand(TeacherId, form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("ExamForm", await sender.Send(new FillExamFormQuery(TeacherId, form, CurrentUserName)));
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Exams));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteExam(int id)
    {
        Report(await sender.Send(new DeleteExamCommand(TeacherId, id)));
        return RedirectToAction(nameof(Exams));
    }

    [HttpGet]
    public async Task<IActionResult> Gradebook(int id)
    {
        var model = await sender.Send(new GetGradebookQuery(TeacherId, id, CurrentUserName));
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMarks(int id, List<MarkInput> rows)
    {
        Report(await sender.Send(new SaveMarksCommand(TeacherId, id, rows)));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddExamStudent(int id, Guid studentId)
    {
        Report(await sender.Send(new AddExamStudentCommand(TeacherId, id, studentId)));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseResults(int id, bool release = true)
    {
        Report(await sender.Send(new SetResultsReleasedCommand(TeacherId, id, release)));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    // ---------- working hours and time off ----------

    [HttpGet]
    public async Task<IActionResult> Availability()
    {
        return View(await sender.Send(new GetAvailabilityPageQuery(TeacherId, CurrentUserName)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWorkingHours(WorkingHoursInput input)
    {
        Report(await sender.Send(new AddWorkingHoursCommand(TeacherId, input)));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveWorkingHours(int id)
    {
        Report(await sender.Send(new RemoveWorkingHoursCommand(TeacherId, id)));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBookingSettings([Bind(Prefix = "Booking")] BookingSettingsInput input)
    {
        Report(await sender.Send(new SaveBookingSettingsCommand(TeacherId, input)));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTimeOff(TimeOffInput input)
    {
        Report(await sender.Send(new AddTimeOffCommand(TeacherId, input)));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTimeOff(int id)
    {
        Report(await sender.Send(new RemoveTimeOffCommand(TeacherId, id)));
        return RedirectToAction(nameof(Availability));
    }

    // ---------- shared ----------

    private async Task<IActionResult> RedisplayAsync(ClassGroupFormViewModel form)
    {
        return View("GroupForm", await sender.Send(new FillClassFormQuery(TeacherId, form, CurrentUserName)));
    }

    private void Report(GroupResult result)
    {
        if (result.Succeeded)
        {
            TempData["Success"] = result.Notice;
        }
        else
        {
            TempData["Error"] = result.Error;
        }
    }

    private string CurrentUserName => User.FindFirstValue(EduTracking.Application.Accounts.AccountClaims.FullName) ?? User.Identity?.Name ?? T("Teacher");

    /// <summary>A teacher's profile shares its key with the account, so this is both.</summary>
    private Guid TeacherId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
