using EduTracking.Domain.Common;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// The Users &gt; Teachers screens. A teacher is an <see cref="ApplicationUser"/> in the
/// Teacher role plus a <see cref="Teacher"/> profile; account work is delegated to
/// <see cref="AccountManager"/>.
/// </summary>
public sealed class TeacherAdminSupport(IApplicationDbContext db)
{
    public async Task<IReadOnlyList<SubjectOption>> GetSubjectOptionsAsync() =>
        await db.Subjects
            .Where(s => s.IsActive)
            .OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name)
            .Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name))
            .ToListAsync();

    // ---------- helpers ----------

    internal static IQueryable<Teacher> ApplyFilters(IQueryable<Teacher> query, TeacherFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(t =>
                t.User.SearchName.Contains(SearchText.Normalize(search)) ||
                t.User.Email!.Contains(search) ||
                t.User.UserName!.Contains(search));
        }

        if (filter.SubjectId is int subjectId)
        {
            query = query.Where(t => t.Subjects.Any(ts => ts.SubjectId == subjectId));
        }

        return filter.Status switch
        {
            AccountStatus.Active => query.Where(t => t.User.IsActive && !t.User.MustChangePassword),
            AccountStatus.Pending => query.Where(t => t.User.IsActive && t.User.MustChangePassword),
            AccountStatus.Inactive => query.Where(t => !t.User.IsActive && !t.User.AwaitingApproval),
            AccountStatus.AwaitingApproval => query.Where(t => t.User.AwaitingApproval),
            _ => query
        };
    }

    internal async Task<IReadOnlyList<StatCard>> GetStatsAsync()
    {
        var total = await db.Teachers.CountAsync();
        var active = await db.Teachers.CountAsync(t => t.User.IsActive);
        var accepting = await db.Teachers.CountAsync(t => t.User.IsActive && t.IsAcceptingBookings);
        var averageRate = await db.Teachers.Select(t => (decimal?)t.HourlyRate).AverageAsync() ?? 0m;

        return
        [
            new StatCard(N("Total Teachers"), total.ToString(), null, "bi-person-badge", "purple"),
            new StatCard(N("Active"), active.ToString(), null, "bi-check2-circle", "green"),
            new StatCard(N("Accepting Bookings"), accepting.ToString(), null, "bi-calendar-check", "blue"),
            new StatCard(N("Avg. Hourly Rate"), $"EGP {averageRate:N0}", null, "bi-cash-coin", "orange")
        ];
    }

    internal void AddSubjects(Guid teacherId, IEnumerable<int> subjectIds)
    {
        foreach (var subjectId in subjectIds.Distinct())
        {
            db.TeacherSubjects.Add(new TeacherSubject { TeacherId = teacherId, SubjectId = subjectId });
        }
    }

    internal void SyncSubjects(Teacher teacher, List<int> subjectIds)
    {
        // The form lists active subjects only, so links to deactivated ones are kept as they are.
        foreach (var link in teacher.Subjects.Where(ts => ts.Subject.IsActive && !subjectIds.Contains(ts.SubjectId)).ToList())
        {
            db.TeacherSubjects.Remove(link);
        }

        var existing = teacher.Subjects.Select(ts => ts.SubjectId).ToHashSet();
        AddSubjects(teacher.UserId, subjectIds.Where(id => !existing.Contains(id)));
    }
}
