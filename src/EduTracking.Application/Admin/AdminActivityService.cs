using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>What kind of thing happened, for filtering the activity log.</summary>
public enum ActivityKind
{
    Accounts,
    Requests,
    Classes,
    Meetings,
    Exams
}

/// <summary>Something that happened, with when it happened.</summary>
public record ActivityEntry(DateTime AtUtc, ActivityKind Kind, string Title, string Icon, string Tone, string? Link);

/// <summary>
/// An activity feed built from timestamps the system already stores: accounts created,
/// join requests and their answers, classes created, meetings cancelled, attendance taken,
/// exams created and results released. It is not an audit trail - edits that leave no
/// timestamp behind do not show - but every line is a real event.
/// </summary>
public class AdminActivityService(IApplicationDbContext db)
{
    /// <summary>Newest first. Each source contributes at most <c>skip + take</c> rows before merging.</summary>
    public async Task<IReadOnlyList<ActivityEntry>> GetAsync(int take, int skip = 0, ActivityKind? kind = null)
    {
        var per = skip + take;
        var entries = new List<ActivityEntry>();

        if (kind is null or ActivityKind.Accounts)
        {
            var users = await db.Users
                .AsNoTracking()
                .OrderByDescending(u => u.CreatedAtUtc)
                .Take(per)
                .Select(u => new
                {
                    u.Id,
                    u.FullName,
                    u.CreatedAtUtc,
                    u.IsSelfRegistered,
                    Role = db.UserRoles.Where(ur => ur.UserId == u.Id)
                        .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                        .FirstOrDefault()
                })
                .ToListAsync();

            entries.AddRange(users.Select(u => new ActivityEntry(u.CreatedAtUtc, ActivityKind.Accounts,
                $"New {(u.Role ?? "user").ToLowerInvariant()} account: {u.FullName}{(u.IsSelfRegistered ? " (signed up)" : "")}", "bi-person-plus", Ui.RoleTone(u.Role ?? ""),
                EditLink(u.Role, u.Id))));
        }

        if (kind is null or ActivityKind.Requests)
        {
            var asked = await db.BookingRequests
                .AsNoTracking()
                .OrderByDescending(r => r.RequestedAtUtc)
                .Take(per)
                .Select(r => new
                {
                    r.RequestedAtUtc,
                    Student = r.Student.User.FullName,
                    Class = r.ClassGroup.Title ?? r.ClassGroup.Subject.Name,
                    r.ClassGroupId,
                    ByParent = r.RequestedByUserId != r.StudentId
                })
                .ToListAsync();

            entries.AddRange(asked.Select(r => new ActivityEntry(r.RequestedAtUtc, ActivityKind.Requests,
                $"{r.Student} asked to join {r.Class}{(r.ByParent ? " (sent by a parent)" : "")}", "bi-hourglass-split", "orange",
                ClassLink(r.ClassGroupId))));

            var answered = await db.BookingRequests
                .AsNoTracking()
                .Where(r => r.DecidedAtUtc != null)
                .OrderByDescending(r => r.DecidedAtUtc)
                .Take(per)
                .Select(r => new
                {
                    At = r.DecidedAtUtc!.Value,
                    r.Status,
                    Student = r.Student.User.FullName,
                    Teacher = r.Teacher.User.FullName,
                    Class = r.ClassGroup.Title ?? r.ClassGroup.Subject.Name,
                    r.ClassGroupId
                })
                .ToListAsync();

            entries.AddRange(answered.Select(r => new ActivityEntry(r.At, ActivityKind.Requests,
                r.Status switch
                {
                    BookingRequestStatus.Approved => $"{r.Teacher} let {r.Student} into {r.Class}",
                    BookingRequestStatus.Declined => $"{r.Teacher} declined {r.Student} for {r.Class}",
                    BookingRequestStatus.WithdrawnByStudent => $"{r.Student}'s request for {r.Class} was withdrawn",
                    _ => $"{r.Student}'s request for {r.Class} expired"
                },
                r.Status == BookingRequestStatus.Approved ? "bi-check2-circle" : "bi-x-circle",
                r.Status == BookingRequestStatus.Approved ? "green" : "gray",
                ClassLink(r.ClassGroupId))));
        }

        if (kind is null or ActivityKind.Classes)
        {
            var classes = await db.ClassGroups
                .AsNoTracking()
                .OrderByDescending(g => g.CreatedAtUtc)
                .Take(per)
                .Select(g => new { g.Id, g.CreatedAtUtc, Teacher = g.Teacher.User.FullName, Name = g.Title ?? g.Subject.Name, g.GradeLevel })
                .ToListAsync();

            entries.AddRange(classes.Select(g => new ActivityEntry(g.CreatedAtUtc, ActivityKind.Classes,
                $"{g.Teacher} created the class {g.Name} ({Ui.GradeLabel(g.GradeLevel)})", "bi-collection", "purple",
                ClassLink(g.Id))));
        }

        if (kind is null or ActivityKind.Meetings)
        {
            var cancelled = await db.Sessions
                .AsNoTracking()
                .Where(s => s.Status == SessionStatus.CancelledByTeacher && s.UpdatedAtUtc != null)
                .OrderByDescending(s => s.UpdatedAtUtc)
                .Take(per)
                .Select(s => new { At = s.UpdatedAtUtc!.Value, Teacher = s.Teacher.User.FullName, Name = s.ClassGroup.Title ?? s.Subject.Name, s.StartUtc, s.ClassGroupId })
                .ToListAsync();

            entries.AddRange(cancelled.Select(s => new ActivityEntry(s.At, ActivityKind.Meetings,
                $"{s.Teacher} cancelled {s.Name} on {s.StartUtc:MMM d}", "bi-calendar-x", "red", ClassLink(s.ClassGroupId))));

            var marked = await db.SessionParticipants
                .AsNoTracking()
                .Where(p => p.MarkedAtUtc != null)
                .GroupBy(p => p.SessionId)
                .Select(g => new { SessionId = g.Key, At = g.Max(p => p.MarkedAtUtc)!.Value, Count = g.Count() })
                .OrderByDescending(g => g.At)
                .Take(per)
                .Join(db.Sessions, g => g.SessionId, s => s.Id, (g, s) => new
                {
                    g.At, g.Count, Teacher = s.Teacher.User.FullName, Name = s.ClassGroup.Title ?? s.Subject.Name, s.StartUtc, s.ClassGroupId
                })
                .ToListAsync();

            entries.AddRange(marked.Select(m => new ActivityEntry(m.At, ActivityKind.Meetings,
                $"{m.Teacher} took attendance for {m.Name} on {m.StartUtc:MMM d} ({m.Count} student{(m.Count == 1 ? "" : "s")})",
                "bi-clipboard-check", "green", ClassLink(m.ClassGroupId))));
        }

        if (kind is null or ActivityKind.Exams)
        {
            var created = await db.Exams
                .AsNoTracking()
                .OrderByDescending(e => e.CreatedAtUtc)
                .Take(per)
                .Select(e => new { e.Id, e.CreatedAtUtc, e.Title, Teacher = e.CreatedByTeacher.User.FullName, e.IsPublished })
                .ToListAsync();

            entries.AddRange(created.Select(e => new ActivityEntry(e.CreatedAtUtc, ActivityKind.Exams,
                $"{e.Teacher} {(e.IsPublished ? "set" : "drafted")} the exam “{e.Title}”", "bi-file-earmark-text", "blue",
                ExamLink(e.Id))));

            var released = await db.Exams
                .AsNoTracking()
                .Where(e => e.ResultsReleasedAtUtc != null)
                .OrderByDescending(e => e.ResultsReleasedAtUtc)
                .Take(per)
                .Select(e => new { e.Id, At = e.ResultsReleasedAtUtc!.Value, e.Title, Teacher = e.CreatedByTeacher.User.FullName })
                .ToListAsync();

            entries.AddRange(released.Select(e => new ActivityEntry(e.At, ActivityKind.Exams,
                $"{e.Teacher} released the results of “{e.Title}”", "bi-award", "indigo", ExamLink(e.Id))));
        }

        return [.. entries.OrderByDescending(e => e.AtUtc).Skip(skip).Take(take)];
    }

    public static string TimeAgo(DateTime utc, DateTime nowUtc)
    {
        var span = nowUtc - utc;
        return span.TotalMinutes < 1 ? "just now"
            : span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes} min ago"
            : span.TotalHours < 24 ? $"{(int)span.TotalHours} hour{((int)span.TotalHours == 1 ? "" : "s")} ago"
            : span.TotalDays < 30 ? $"{(int)span.TotalDays} day{((int)span.TotalDays == 1 ? "" : "s")} ago"
            : utc.ToString("MMM d, yyyy");
    }

    private static string ClassLink(int groupId) => $"/Admin/Class/{groupId}";

    private static string ExamLink(int examId) => $"/Admin/Exam/{examId}";

    private static string? EditLink(string? role, Guid id) => role switch
    {
        AppRoles.Teacher => $"/Admin/EditTeacher/{id}",
        AppRoles.Student => $"/Admin/EditStudent/{id}",
        AppRoles.Parent => $"/Admin/EditParent/{id}",
        AppRoles.Admin => $"/Admin/EditAdmin/{id}",
        _ => null
    };
}
