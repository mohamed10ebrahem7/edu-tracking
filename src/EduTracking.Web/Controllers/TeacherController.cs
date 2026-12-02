using System.Security.Claims;
using EduTracking.Domain.Identity;
using EduTracking.Application.Teaching;
using EduTracking.Application.Accounts;
using EduTracking.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The teacher panel. Every query and every post is scoped to the signed-in teacher's id,
/// so one teacher can never reach another's class or block.
/// </summary>
[Authorize(Roles = AppRoles.Teacher)]
public class TeacherController(
    TeacherScheduleService schedule,
    ClassGroupService groups,
    TeacherAvailabilityService availability,
    TeacherMeetingService meetings,
    TeacherClassesService classes,
    TeacherExamService exams,
    TeacherStudentsService students) : Controller
{
    public IActionResult Index() => RedirectToAction(nameof(Schedule));

    // ---------- the weekly schedule ----------

    [HttpGet]
    public async Task<IActionResult> Schedule(DateOnly? week)
    {
        return View(await schedule.GetWeekAsync(TeacherId, week, CurrentUserName));
    }

    // ---------- classes ----------

    [HttpGet]
    public async Task<IActionResult> Classes()
    {
        return View(await classes.GetAsync(TeacherId, CurrentUserName));
    }

    [HttpGet]
    public async Task<IActionResult> CreateGroup(DateOnly? date, TimeOnly? start, TimeOnly? end)
    {
        return View("GroupForm", await groups.NewFormAsync(TeacherId, date, start, end, CurrentUserName));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGroup(ClassGroupFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayAsync(form);
        }

        var result = await groups.CreateAsync(TeacherId, form);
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
        var form = await groups.GetForEditAsync(TeacherId, id, CurrentUserName);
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

        var result = await groups.UpdateAsync(TeacherId, form);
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
        var detail = await groups.GetDetailAsync(TeacherId, id, CurrentUserName);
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
        Report(await groups.ApproveRequestAsync(TeacherId, id, TeacherId));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAll(int groupId)
    {
        Report(await groups.ApproveAllAsync(TeacherId, groupId, TeacherId));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineRequest(long id, int groupId, string? message)
    {
        Report(await groups.DeclineRequestAsync(TeacherId, id, message, TeacherId));
        return RedirectToAction(nameof(Group), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int id, Guid studentId)
    {
        Report(await groups.RemoveMemberAsync(TeacherId, id, studentId, TeacherId));
        return RedirectToAction(nameof(Group), new { id });
    }

    /// <summary>Closes one meeting of a class, which turns that block grey on the schedule.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseOccurrence(long id, byte[]? rowVersion, DateOnly? week, int? groupId)
    {
        Report(await groups.CloseOccurrenceAsync(TeacherId, id, rowVersion));

        return groupId is { } group and > 0
            ? RedirectToAction(nameof(Group), new { id = group })
            : RedirectToAction(nameof(Schedule), new { week });
    }

    // ---------- one meeting ----------

    [HttpGet]
    public async Task<IActionResult> Meeting(long id)
    {
        var meeting = await meetings.GetAsync(TeacherId, id, CurrentUserName);
        return meeting is null ? NotFound() : View(meeting);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMeetingLink(long id, string? meetingUrl)
    {
        Report(await meetings.SetLinkAsync(TeacherId, id, meetingUrl));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelMeeting(long id, string? reason)
    {
        Report(await meetings.CancelAsync(TeacherId, id, reason));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAttendance(long id, List<AttendanceInput> rows)
    {
        Report(await meetings.SaveAttendanceAsync(TeacherId, id, rows));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReport(long id, string? topicsCovered, string? homework)
    {
        Report(await meetings.SaveReportAsync(TeacherId, id, topicsCovered, homework));
        return RedirectToAction(nameof(Meeting), new { id });
    }

    // ---------- students ----------

    [HttpGet]
    public async Task<IActionResult> Students(string? search)
    {
        return View(await students.ListAsync(TeacherId, CurrentUserName, search));
    }

    [HttpGet]
    public async Task<IActionResult> Student(Guid id)
    {
        var model = await students.GetAsync(TeacherId, id, CurrentUserName);
        return model is null ? NotFound() : View(model);
    }

    // ---------- exams ----------

    [HttpGet]
    public async Task<IActionResult> Exams()
    {
        return View(await exams.ListAsync(TeacherId, CurrentUserName));
    }

    [HttpGet]
    public async Task<IActionResult> CreateExam()
    {
        return View("ExamForm", await exams.NewFormAsync(TeacherId, CurrentUserName));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateExam(ExamFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("ExamForm", await exams.FillAsync(TeacherId, form, CurrentUserName));
        }

        var result = await exams.CreateAsync(TeacherId, form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("ExamForm", await exams.FillAsync(TeacherId, form, CurrentUserName));
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Exams));
    }

    [HttpGet]
    public async Task<IActionResult> EditExam(int id)
    {
        var form = await exams.GetForEditAsync(TeacherId, id, CurrentUserName);
        return form is null ? NotFound() : View("ExamForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditExam(ExamFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("ExamForm", await exams.FillAsync(TeacherId, form, CurrentUserName));
        }

        var result = await exams.UpdateAsync(TeacherId, form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("ExamForm", await exams.FillAsync(TeacherId, form, CurrentUserName));
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Exams));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteExam(int id)
    {
        Report(await exams.DeleteAsync(TeacherId, id));
        return RedirectToAction(nameof(Exams));
    }

    [HttpGet]
    public async Task<IActionResult> Gradebook(int id)
    {
        var model = await exams.GetGradebookAsync(TeacherId, id, CurrentUserName);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMarks(int id, List<MarkInput> rows)
    {
        Report(await exams.SaveMarksAsync(TeacherId, id, rows));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddExamStudent(int id, Guid studentId)
    {
        Report(await exams.AddStudentAsync(TeacherId, id, studentId));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseResults(int id, bool release = true)
    {
        Report(await exams.SetResultsReleasedAsync(TeacherId, id, release));
        return RedirectToAction(nameof(Gradebook), new { id });
    }

    // ---------- working hours and time off ----------

    [HttpGet]
    public async Task<IActionResult> Availability()
    {
        return View(await availability.GetPageAsync(TeacherId, CurrentUserName));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWorkingHours(WorkingHoursInput input)
    {
        Report(await availability.AddWorkingHoursAsync(TeacherId, input));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveWorkingHours(int id)
    {
        Report(await availability.RemoveWorkingHoursAsync(TeacherId, id));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBookingSettings([Bind(Prefix = "Booking")] BookingSettingsInput input)
    {
        Report(await availability.SaveBookingSettingsAsync(TeacherId, input));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTimeOff(TimeOffInput input)
    {
        Report(await availability.AddTimeOffAsync(TeacherId, input));
        return RedirectToAction(nameof(Availability));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTimeOff(int id)
    {
        Report(await availability.RemoveTimeOffAsync(TeacherId, id));
        return RedirectToAction(nameof(Availability));
    }

    // ---------- shared ----------

    private async Task<IActionResult> RedisplayAsync(ClassGroupFormViewModel form)
    {
        return View("GroupForm", await groups.FillChoicesAsync(TeacherId, form, CurrentUserName));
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
