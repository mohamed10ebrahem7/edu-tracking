using EduTracking.Domain.Common;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Subjects. Subjects carry an English and an Arabic name; Arabic pages show the
/// Arabic one. A deactivated subject keeps its history but is no longer offered for new teachers,
/// classes, exams or private sessions. Only a subject nothing uses can be deleted.
/// </summary>
public class AdminSubjectService(IApplicationDbContext db)
{
    public async Task<AdminSubjectsViewModel> GetPageAsync(string currentUserName, string? search, string? status)
    {
        var all = await db.Subjects
            .OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name)
            .Select(s => new AdminSubjectRow(
                s.Id, s.Name, s.NameAr, s.Code, s.Description, s.IsActive,
                s.Teachers.Count, s.ClassGroups.Count, s.Exams.Count)
            {
                CanDelete = !s.Teachers.Any() && !s.ClassGroups.Any() && !s.Sessions.Any() && !s.Exams.Any()
            })
            .ToListAsync();

        IEnumerable<AdminSubjectRow> rows = all;
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            rows = rows.Where(s =>
                s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (s.NameAr is not null && SearchText.Normalize(s.NameAr).Contains(SearchText.Normalize(term))));
        }

        rows = status switch
        {
            AccountStatus.Active => rows.Where(s => s.IsActive),
            AccountStatus.Inactive => rows.Where(s => !s.IsActive),
            _ => rows
        };

        return new AdminSubjectsViewModel
        {
            CurrentUserName = currentUserName,
            Search = term,
            Status = status,
            Subjects = [.. rows],
            Stats =
            [
                new StatCard(N("Subjects"), all.Count.ToString(), null, "bi-book", "blue"),
                new StatCard(N("Active"), all.Count(s => s.IsActive).ToString(), null, "bi-check-circle", "green"),
                new StatCard(N("Inactive"), all.Count(s => !s.IsActive).ToString(), null, "bi-pause-circle", "gray"),
                new StatCard(N("Without an Arabic name"), all.Count(s => string.IsNullOrWhiteSpace(s.NameAr)).ToString(), null, "bi-translate", "orange")
            ]
        };
    }

    public async Task<SubjectFormViewModel?> GetForEditAsync(int id) =>
        await db.Subjects
            .Where(s => s.Id == id)
            .Select(s => new SubjectFormViewModel
            {
                Id = s.Id,
                Name = s.Name,
                NameAr = s.NameAr ?? "",
                Code = s.Code,
                Description = s.Description,
                IsActive = s.IsActive
            })
            .FirstOrDefaultAsync();

    public async Task<SubjectResult> CreateAsync(SubjectFormViewModel form)
    {
        var subject = new Subject();
        var error = await ApplyAsync(subject, form);
        if (error is not null)
        {
            return SubjectResult.Fail(error);
        }

        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        form.Id = subject.Id;
        return SubjectResult.Ok();
    }

    public async Task<SubjectResult> UpdateAsync(SubjectFormViewModel form)
    {
        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == form.Id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        var error = await ApplyAsync(subject, form);
        if (error is not null)
        {
            return SubjectResult.Fail(error);
        }

        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }

    public async Task<SubjectResult> SetActiveAsync(int id, bool isActive)
    {
        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        subject.IsActive = isActive;
        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }

    public async Task<SubjectResult> DeleteAsync(int id)
    {
        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        var inUse = await db.TeacherSubjects.AnyAsync(t => t.SubjectId == id)
            || await db.ClassGroups.AnyAsync(g => g.SubjectId == id)
            || await db.Sessions.AnyAsync(s => s.SubjectId == id)
            || await db.Exams.AnyAsync(e => e.SubjectId == id);
        if (inUse)
        {
            return SubjectResult.Fail(T("This subject is used by teachers, classes or exams, so it cannot be deleted. Deactivate it instead."));
        }

        db.Subjects.Remove(subject);
        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }

    /// <summary>Copies the form onto <paramref name="subject"/>, or returns why it cannot be saved.</summary>
    private async Task<string?> ApplyAsync(Subject subject, SubjectFormViewModel form)
    {
        var name = form.Name.Trim();
        var nameAr = form.NameAr.Trim();
        var code = form.Code.Trim().ToUpperInvariant();
        var others = db.Subjects.Where(s => s.Id != subject.Id);

        // Compared in memory so the check ignores case the same way on every database.
        var taken = await others.Select(s => new { s.Name, s.NameAr, s.Code }).ToListAsync();
        if (taken.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return T("Another subject is already called {0}.", name);
        }

        if (taken.Any(s => s.NameAr is not null && SearchText.Normalize(s.NameAr) == SearchText.Normalize(nameAr)))
        {
            return T("Another subject is already called {0}.", nameAr);
        }

        if (taken.Any(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase)))
        {
            return T("Another subject already uses the code {0}.", code);
        }

        subject.Name = name;
        subject.NameAr = nameAr;
        subject.Code = code;
        subject.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
        subject.IsActive = form.IsActive;
        return null;
    }
}
