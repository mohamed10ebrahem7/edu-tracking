using System.Security.Claims;
using EduTracking.Application.Accounts;
using EduTracking.Application.Admin;
using EduTracking.Domain.Identity;
using EduTracking.Domain;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController(ISender sender) : Controller
{
    /// <summary>The dashboard; <paramref name="role"/> filters the "Recent Users" table.</summary>
    public async Task<IActionResult> Index(string? role)
    {
        return View(await sender.Send(new GetAdminDashboardQuery(CurrentUserId, CurrentUserName, role)));
    }

    // ---------- approvals ----------

    [HttpGet]
    public async Task<IActionResult> Approvals()
    {
        return View(await sender.Send(new GetApprovalsQuery(CurrentUserName)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The account");
        Report(await sender.Send(new ApproveAccountCommand(id)), T("{0} is approved and can sign in.", name));
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The account");
        Report(await sender.Send(new DeclineAccountCommand(id)), T("{0} was declined and stays deactivated.", name));
        return RedirectToAction(nameof(Approvals));
    }

    // ---------- classes ----------

    [HttpGet]
    public async Task<IActionResult> Classes(string? search, Guid? teacherId, int? subjectId, GradeLevel? gradeLevel,
        string? status, int page = 1)
    {
        var filter = new ClassFilter
        {
            Search = search, TeacherId = teacherId, SubjectId = subjectId, GradeLevel = gradeLevel, Status = status, Page = page
        };
        return View(await sender.Send(new GetAdminClassesQuery(filter, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> Class(int id)
    {
        var model = await sender.Send(new GetAdminClassQuery(id, CurrentUserId, CurrentUserName));
        return model is null ? NotFound() : View(model);
    }

    // ---------- sessions ----------

    [HttpGet]
    public async Task<IActionResult> Sessions(DateOnly? week, Guid? teacherId, string? status)
    {
        return View(await sender.Send(new GetAdminSessionsQuery(CurrentUserId, CurrentUserName, week, teacherId, status)));
    }

    // ---------- exams ----------

    [HttpGet]
    public async Task<IActionResult> Exams(string? search, Guid? teacherId, int? subjectId, string? status, int page = 1)
    {
        var filter = new ExamFilter { Search = search, TeacherId = teacherId, SubjectId = subjectId, Status = status, Page = page };
        return View(await sender.Send(new GetAdminExamsQuery(CurrentUserId, filter, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> Exam(int id)
    {
        var model = await sender.Send(new GetAdminExamQuery(CurrentUserId, id, CurrentUserName));
        return model is null ? NotFound() : View(model);
    }

    // ---------- reports ----------

    [HttpGet]
    public async Task<IActionResult> Reports(DateOnly? from, DateOnly? to)
    {
        return View(await sender.Send(new GetAdminReportQuery(CurrentUserId, CurrentUserName, from, to)));
    }

    // ---------- settings ----------

    [HttpGet]
    public async Task<IActionResult> Activity(ActivityKind? kind, int page = 1)
    {
        return View(await sender.Send(new GetActivityLogQuery(CurrentUserId, CurrentUserName, kind, page)));
    }

    [HttpGet]
    public async Task<IActionResult> Roles()
    {
        return View(await sender.Send(new GetRolesQuery(CurrentUserName)));
    }

    // ---------- subjects ----------

    [HttpGet]
    public async Task<IActionResult> Subjects(string? search, string? status)
    {
        return View(await sender.Send(new GetSubjectsPageQuery(CurrentUserName, search, status)));
    }

    [HttpGet]
    public IActionResult CreateSubject()
    {
        return View("SubjectForm", new SubjectFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubject(SubjectFormViewModel form)
    {
        form.Id = null;
        if (!ModelState.IsValid)
        {
            return View("SubjectForm", form);
        }

        var result = await sender.Send(new CreateSubjectCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("SubjectForm", form);
        }

        TempData["Success"] = T("{0} was created.", SubjectName(form));
        return RedirectToAction(nameof(Subjects));
    }

    [HttpGet]
    public async Task<IActionResult> EditSubject(int id)
    {
        var form = await sender.Send(new GetSubjectForEditQuery(id));
        return form is null ? NotFound() : View("SubjectForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSubject(SubjectFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("SubjectForm", form);
        }

        var result = await sender.Send(new UpdateSubjectCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("SubjectForm", form);
        }

        TempData["Success"] = T("{0} was updated.", SubjectName(form));
        return RedirectToAction(nameof(Subjects));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetSubjectActive(int id, bool isActive)
    {
        var result = await sender.Send(new SetSubjectActiveCommand(id, isActive));
        Report(result, isActive ? T("The subject was reactivated.") : T("The subject was deactivated."));
        return RedirectToAction(nameof(Subjects));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubject(int id)
    {
        var result = await sender.Send(new DeleteSubjectCommand(id));
        Report(result, T("The subject was deleted."));
        return RedirectToAction(nameof(Subjects));
    }

    private static string SubjectName(SubjectFormViewModel form) =>
        IsArabic && !string.IsNullOrWhiteSpace(form.NameAr) ? form.NameAr.Trim() : form.Name.Trim();

    // ---------- teachers ----------

    [HttpGet]
    public async Task<IActionResult> Teachers(string? search, int? subjectId, string? status, int page = 1)
    {
        var filter = new TeacherFilter
        {
            Search = search,
            SubjectId = subjectId,
            Status = status,
            Page = page
        };

        return View(await sender.Send(new GetTeachersPageQuery(filter, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> CreateTeacher()
    {
        var form = new TeacherFormViewModel
        {
            AvailableSubjects = await sender.Send(new GetSubjectOptionsQuery())
        };

        return View("TeacherForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTeacher(TeacherFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayTeacherAsync(form);
        }

        var result = await sender.Send(new CreateTeacherCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayTeacherAsync(form);
        }

        TempData["Success"] = T("{0} was created. Temporary password: {1}", form.FullName, result.TemporaryPassword);
        return RedirectToAction(nameof(Teachers));
    }

    [HttpGet]
    public async Task<IActionResult> EditTeacher(Guid id)
    {
        var form = await sender.Send(new GetTeacherForEditQuery(id));
        if (form is null)
        {
            return NotFound();
        }

        return View("TeacherForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTeacher(TeacherFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayTeacherAsync(form);
        }

        var result = await sender.Send(new UpdateTeacherCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayTeacherAsync(form);
        }

        TempData["Success"] = T("{0} was updated.", form.FullName);
        return RedirectToAction(nameof(Teachers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTeacherActive(Guid id, bool isActive)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The teacher");
        var result = await sender.Send(new SetAccountActiveCommand(id, isActive));

        Report(result, isActive ? T("{0} was reactivated.", name) : T("{0} was deactivated.", name));
        return RedirectToAction(nameof(Teachers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetTeacherPassword(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The teacher");
        var result = await sender.Send(new ResetAccountPasswordCommand(id));

        Report(result, T("New temporary password for {0}: {1}", name, result.TemporaryPassword));
        return RedirectToAction(nameof(Teachers));
    }

    // ---------- students ----------

    [HttpGet]
    public async Task<IActionResult> Students(string? search, GradeLevel? gradeLevel, string? status, int page = 1)
    {
        var filter = new StudentFilter
        {
            Search = search,
            GradeLevel = gradeLevel,
            Status = status,
            Page = page
        };

        return View(await sender.Send(new GetStudentsPageQuery(filter, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> CreateStudent()
    {
        var form = new StudentFormViewModel
        {
            AvailableParents = await sender.Send(new GetParentOptionsQuery())
        };

        return View("StudentForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStudent(StudentFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayStudentAsync(form);
        }

        var result = await sender.Send(new CreateStudentCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayStudentAsync(form);
        }

        TempData["Success"] = T("{0} was created. Temporary password: {1}", form.FullName, result.TemporaryPassword);
        return RedirectToAction(nameof(Students));
    }

    [HttpGet]
    public async Task<IActionResult> EditStudent(Guid id)
    {
        var form = await sender.Send(new GetStudentForEditQuery(id));
        if (form is null)
        {
            return NotFound();
        }

        return View("StudentForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStudent(StudentFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayStudentAsync(form);
        }

        var result = await sender.Send(new UpdateStudentCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayStudentAsync(form);
        }

        TempData["Success"] = T("{0} was updated.", form.FullName);
        return RedirectToAction(nameof(Students));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStudentActive(Guid id, bool isActive)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The student");
        var result = await sender.Send(new SetAccountActiveCommand(id, isActive));

        Report(result, isActive ? T("{0} was reactivated.", name) : T("{0} was deactivated.", name));
        return RedirectToAction(nameof(Students));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetStudentPassword(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The student");
        var result = await sender.Send(new ResetAccountPasswordCommand(id));

        Report(result, T("New temporary password for {0}: {1}", name, result.TemporaryPassword));
        return RedirectToAction(nameof(Students));
    }

    // ---------- parents ----------

    [HttpGet]
    public async Task<IActionResult> Parents(string? search, string? status, bool? withoutChildren, int page = 1)
    {
        var filter = new ParentFilter
        {
            Search = search,
            Status = status,
            WithoutChildren = withoutChildren,
            Page = page
        };

        return View(await sender.Send(new GetParentsPageQuery(filter, CurrentUserName)));
    }

    [HttpGet]
    public async Task<IActionResult> CreateParent()
    {
        var form = new ParentFormViewModel
        {
            AvailableStudents = await sender.Send(new GetStudentOptionsQuery())
        };

        return View("ParentForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateParent(ParentFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayParentAsync(form);
        }

        var result = await sender.Send(new CreateParentCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayParentAsync(form);
        }

        TempData["Success"] = T("{0} was created. Temporary password: {1}", form.FullName, result.TemporaryPassword);
        return RedirectToAction(nameof(Parents));
    }

    [HttpGet]
    public async Task<IActionResult> EditParent(Guid id)
    {
        var form = await sender.Send(new GetParentForEditQuery(id));
        if (form is null)
        {
            return NotFound();
        }

        return View("ParentForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditParent(ParentFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayParentAsync(form);
        }

        var result = await sender.Send(new UpdateParentCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayParentAsync(form);
        }

        TempData["Success"] = T("{0} was updated.", form.FullName);
        return RedirectToAction(nameof(Parents));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetParentActive(Guid id, bool isActive)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The parent");
        var result = await sender.Send(new SetAccountActiveCommand(id, isActive));

        Report(result, isActive ? T("{0} was reactivated.", name) : T("{0} was deactivated.", name));
        return RedirectToAction(nameof(Parents));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetParentPassword(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The parent");
        var result = await sender.Send(new ResetAccountPasswordCommand(id));

        Report(result, T("New temporary password for {0}: {1}", name, result.TemporaryPassword));
        return RedirectToAction(nameof(Parents));
    }

    // ---------- admins ----------

    [HttpGet]
    public async Task<IActionResult> Admins(string? search, string? status, int page = 1)
    {
        var filter = new AdminFilter
        {
            Search = search,
            Status = status,
            Page = page
        };

        return View(await sender.Send(new GetAdminsPageQuery(filter, CurrentUserId, CurrentUserName)));
    }

    [HttpGet]
    public IActionResult CreateAdmin()
    {
        return View("AdminForm", new AdminFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAdmin(AdminFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("AdminForm", form);
        }

        var result = await sender.Send(new CreateAdminCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("AdminForm", form);
        }

        TempData["Success"] = T("{0} was created. Temporary password: {1}", form.FullName, result.TemporaryPassword);
        return RedirectToAction(nameof(Admins));
    }

    [HttpGet]
    public async Task<IActionResult> EditAdmin(Guid id)
    {
        var form = await sender.Send(new GetAdminForEditQuery(id));
        if (form is null)
        {
            return NotFound();
        }

        return View("AdminForm", form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAdmin(AdminFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("AdminForm", form);
        }

        var result = await sender.Send(new UpdateAdminCommand(form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("AdminForm", form);
        }

        TempData["Success"] = T("{0} was updated.", form.FullName);
        return RedirectToAction(nameof(Admins));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAdminActive(Guid id, bool isActive)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The admin");
        var result = await sender.Send(new SetAdminActiveCommand(id, isActive, CurrentUserId));

        Report(result, isActive ? T("{0} was reactivated.", name) : T("{0} was deactivated.", name));
        return RedirectToAction(nameof(Admins));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetAdminPassword(Guid id)
    {
        var name = await sender.Send(new GetAccountNameQuery(id)) ?? T("The admin");
        var result = await sender.Send(new ResetAdminPasswordCommand(id, CurrentUserId));

        Report(result, T("New temporary password for {0}: {1}", name, result.TemporaryPassword));
        return RedirectToAction(nameof(Admins));
    }

    // ---------- shared ----------

    private async Task<IActionResult> RedisplayTeacherAsync(TeacherFormViewModel form)
    {
        form.AvailableSubjects = await sender.Send(new GetSubjectOptionsQuery());
        return View("TeacherForm", form);
    }

    private async Task<IActionResult> RedisplayStudentAsync(StudentFormViewModel form)
    {
        form.AvailableParents = await sender.Send(new GetParentOptionsQuery());
        return View("StudentForm", form);
    }

    private async Task<IActionResult> RedisplayParentAsync(ParentFormViewModel form)
    {
        form.AvailableStudents = await sender.Send(new GetStudentOptionsQuery());
        return View("ParentForm", form);
    }

    private void Report(SubjectResult result, string success) =>
        Report(new AccountResult(result.Succeeded, result.Error), success);

    private void Report(AccountResult result, string success)
    {
        if (result.Succeeded)
        {
            TempData["Success"] = success;
        }
        else
        {
            TempData["Error"] = result.Error;
        }
    }

    private string CurrentUserName => User.FindFirstValue(EduTracking.Application.Accounts.AccountClaims.FullName) ?? User.Identity?.Name ?? T("Admin");

    private Guid CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
