using EduTracking.Domain.Common;
using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// The Users &gt; Students screens. A student is an <see cref="ApplicationUser"/> in the
/// Student role plus a <see cref="Student"/> profile, optionally linked to guardians
/// through <see cref="ParentStudent"/>.
/// </summary>
public sealed class StudentAdminSupport(IApplicationDbContext db)
{
    /// <summary>Parent accounts that can be attached as guardians.</summary>
    public async Task<IReadOnlyList<ParentOption>> GetParentOptionsAsync() =>
        await db.Parents
            .Where(p => p.User.IsActive)
            .OrderBy(p => p.User.FullName)
            .Select(p => new ParentOption(p.UserId, p.User.FullName))
            .ToListAsync();

    // ---------- helpers ----------

    internal static IQueryable<Student> ApplyFilters(IQueryable<Student> query, StudentFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(s =>
                s.User.SearchName.Contains(SearchText.Normalize(search)) ||
                s.User.Email!.Contains(search) ||
                s.User.UserName!.Contains(search) ||
                s.School!.Contains(search));
        }

        if (filter.GradeLevel is GradeLevel grade)
        {
            query = query.Where(s => s.GradeLevel == grade);
        }

        return filter.Status switch
        {
            AccountStatus.Active => query.Where(s => s.User.IsActive && !s.User.MustChangePassword),
            AccountStatus.Pending => query.Where(s => s.User.IsActive && s.User.MustChangePassword),
            AccountStatus.Inactive => query.Where(s => !s.User.IsActive && !s.User.AwaitingApproval),
            AccountStatus.AwaitingApproval => query.Where(s => s.User.AwaitingApproval),
            _ => query
        };
    }

    internal async Task<IReadOnlyList<StatCard>> GetStatsAsync(DateTime weekStart, DateTime weekEnd)
    {
        var total = await db.Students.CountAsync();
        var active = await db.Students.CountAsync(s => s.User.IsActive);

        var sessionsThisWeek = await db.SessionParticipants.CountAsync(p =>
            p.Status == ParticipantStatus.Confirmed &&
            p.Session.StartUtc >= weekStart &&
            p.Session.StartUtc < weekEnd);

        var marked = await db.SessionParticipants.CountAsync(p => p.Attendance != AttendanceStatus.NotMarked);
        var attended = await db.SessionParticipants.CountAsync(p =>
            p.Attendance == AttendanceStatus.Present || p.Attendance == AttendanceStatus.Late);

        var attendance = marked == 0 ? "—" : $"{Math.Round(attended * 100d / marked)}%";

        return
        [
            new StatCard(N("Total Students"), total.ToString(), null, "bi-mortarboard", "purple"),
            new StatCard(N("Active"), active.ToString(), null, "bi-check2-circle", "green"),
            new StatCard(N("Sessions This Week"), sessionsThisWeek.ToString(), null, "bi-calendar-week", "blue"),
            new StatCard(N("Attendance Rate"), attendance, null, "bi-clipboard-check", "orange")
        ];
    }

    internal void AddGuardians(Guid studentId, IEnumerable<Guid> parentIds, bool hasPrimaryContact)
    {
        foreach (var parentId in parentIds.Distinct())
        {
            db.ParentStudents.Add(new ParentStudent
            {
                StudentId = studentId,
                ParentId = parentId,
                Relationship = "Guardian",
                // First guardian attached becomes the contact of record.
                IsPrimaryContact = !hasPrimaryContact
            });

            hasPrimaryContact = true;
        }
    }

    internal void SyncGuardians(Student student, List<Guid> parentIds)
    {
        foreach (var link in student.Parents.Where(ps => !parentIds.Contains(ps.ParentId)).ToList())
        {
            db.ParentStudents.Remove(link);
        }

        var kept = student.Parents.Where(ps => parentIds.Contains(ps.ParentId)).ToList();
        AddGuardians(
            student.UserId,
            parentIds.Where(id => kept.All(ps => ps.ParentId != id)),
            hasPrimaryContact: kept.Any(ps => ps.IsPrimaryContact));
    }
}
