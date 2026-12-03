using EduTracking.Domain.Common;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Subjects. Subjects carry an English and an Arabic name; Arabic pages show the
/// Arabic one. A deactivated subject keeps its history but is no longer offered for new teachers,
/// classes, exams or private sessions. Only a subject nothing uses can be deleted.
/// </summary>
public sealed class AdminSubjectSupport(IApplicationDbContext db)
{
    /// <summary>Copies the form onto <paramref name="subject"/>, or returns why it cannot be saved.</summary>
    internal async Task<string?> ApplyAsync(Subject subject, SubjectFormViewModel form)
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
