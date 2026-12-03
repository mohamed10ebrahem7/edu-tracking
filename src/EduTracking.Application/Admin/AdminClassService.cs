using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Classes. Read-only: classes belong to their teacher, who creates, edits and
/// fills them; the admin sees all of them in one place.
/// </summary>
public class AdminClassService(IApplicationDbContext db)
{
    public async Task<AdminClassesViewModel> ListAsync(ClassFilter filter, string currentUserName)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var query = db.ClassGroups.AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(g => (g.Title != null && g.Title.Contains(term)) || g.Subject.Name.Contains(term) || (g.Subject.NameAr != null && g.Subject.NameAr.Contains(term))
                || g.Teacher.User.SearchName.Contains(SearchText.Normalize(term)));
        }

        if (filter.TeacherId is { } teacher) query = query.Where(g => g.TeacherId == teacher);
        if (filter.SubjectId is { } subject) query = query.Where(g => g.SubjectId == subject);
        if (filter.GradeLevel is { } grade) query = query.Where(g => g.GradeLevel == grade);

        query = filter.Status switch
        {
            ClassFilter.Running => query.Where(g => g.EndDate >= today),
            ClassFilter.Finished => query.Where(g => g.EndDate < today),
            ClassFilter.Full => query.Where(g => g.EndDate >= today && g.MembersCount >= g.MaxStudents),
            ClassFilter.Closed => query.Where(g => g.EndDate >= today && !g.IsOpenForEnrollment),
            _ => query
        };

        var total = await query.CountAsync();
        var page = Math.Max(1, filter.Page);

        var classes = await query
            .AsNoTracking()
            .OrderBy(g => g.EndDate < today).ThenBy(g => IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name).ThenBy(g => g.Teacher.User.FullName)
            .Skip((page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(g => new AdminClassRow(
                g.Id,
                g.Title ?? (IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name),
                IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                g.TeacherId,
                g.Teacher.User.FullName,
                g.GradeLevel,
                g.Kind,
                g.MembersCount,
                g.MaxStudents,
                g.IsOpenForEnrollment,
                g.StartDate,
                g.EndDate,
                g.JoinRequests.Count(r => r.Status == BookingRequestStatus.Pending),
                g.Sessions.Count(s => s.EndUtc <= now && s.Status != SessionStatus.Cancelled && s.Status != SessionStatus.CancelledByTeacher),
                g.Sessions.Count(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)))
            .ToListAsync();

        var running = await db.ClassGroups.CountAsync(g => g.EndDate >= today);
        var places = await db.ClassGroups.Where(g => g.EndDate >= today).SumAsync(g => (int?)g.MaxStudents) ?? 0;
        var taken = await db.ClassGroups.Where(g => g.EndDate >= today).SumAsync(g => (int?)g.MembersCount) ?? 0;
        var waiting = await db.BookingRequests.CountAsync(r => r.Status == BookingRequestStatus.Pending);

        return new AdminClassesViewModel
        {
            CurrentUserName = currentUserName,
            Classes = classes,
            Filter = filter,
            Page = new PageInfo { Current = page, Size = filter.PageSize, TotalItems = total },
            Subjects = await db.Subjects.OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name).Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name)).ToListAsync(),
            Teachers = await db.Teachers.OrderBy(t => t.User.FullName).Select(t => new PersonOption(t.UserId, t.User.FullName)).ToListAsync(),
            Stats =
            [
                new(N("Running classes"), running.ToString(), null, "bi-collection", "purple"),
                new(N("Places taken"), $"{taken}/{places}", places == 0 ? null : T("{0}% full", Math.Round(taken * 100m / places)), "bi-people", "green"),
                new(N("Join requests waiting"), waiting.ToString(), null, "bi-hourglass-split", "orange"),
                new(N("All classes"), (await db.ClassGroups.CountAsync()).ToString(), null, "bi-archive", "blue")
            ]
        };
    }

    public async Task<AdminClassDetailViewModel?> GetAsync(int id, Guid adminId, string currentUserName)
    {
        var g = await db.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id, c.Title, Subject = IsArabic ? c.Subject.NameAr ?? c.Subject.Name : c.Subject.Name, c.TeacherId, Teacher = c.Teacher.User.FullName, c.GradeLevel, c.Kind,
                c.MembersCount, c.MaxStudents, c.IsOpenForEnrollment, c.StartDate, c.EndDate,
                Schedule = c.Schedule.OrderBy(s => s.DayOfWeek).Select(s => new { s.DayOfWeek, s.StartTime, s.EndTime }).ToList(),
                Roster = c.Members.OrderBy(m => m.Status).ThenBy(m => m.Student.User.FullName)
                    .Select(m => new AdminMemberRow(m.StudentId, m.Student.User.FullName, m.Status, m.JoinedAtUtc)).ToList(),
                Requests = c.JoinRequests.Where(r => r.Status == BookingRequestStatus.Pending).OrderBy(r => r.RequestedAtUtc)
                    .Select(r => new
                    {
                        Student = r.Student.User.FullName, r.RequestedAtUtc, r.StudentMessage,
                        SentBy = r.RequestedByUserId == r.StudentId ? null
                            : db.Users.Where(u => u.Id == r.RequestedByUserId).Select(u => u.FullName).FirstOrDefault()
                    }).ToList()
            })
            .FirstOrDefaultAsync();

        if (g is null)
        {
            return null;
        }

        var clock = await AdminClockAsync(adminId);
        var name = g.Title ?? g.Subject;
        var meetings = await MeetingsAsync(db.Sessions.Where(s => s.ClassGroupId == id).OrderBy(s => s.StartUtc), clock);

        return new AdminClassDetailViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Id = g.Id, Name = name, Subject = g.Subject, TeacherId = g.TeacherId, Teacher = g.Teacher,
            GradeLevel = g.GradeLevel, Kind = g.Kind, Members = g.MembersCount, MaxStudents = g.MaxStudents,
            IsOpenForEnrollment = g.IsOpenForEnrollment, StartDate = g.StartDate, EndDate = g.EndDate,
            Schedule = [.. g.Schedule.Select(s => T("{0} {1:HH:mm} - {2:HH:mm} (teacher's time)", Ui.DayName(s.DayOfWeek), s.StartTime, s.EndTime))],
            Roster = g.Roster,
            PendingRequests = [.. g.Requests.Select(r => new AdminRequestRow(r.Student, r.RequestedAtUtc, r.StudentMessage, r.SentBy))],
            Meetings = meetings
        };
    }

    internal async Task<WallClock> AdminClockAsync(Guid adminId) =>
        new(await db.Users.Where(u => u.Id == adminId).Select(u => u.TimeZoneId).FirstOrDefaultAsync());

    /// <summary>
    /// Meetings with how much has been recorded. "Expected" counts the students who were in the
    /// class at the time of the meeting, the same rule the teacher's attendance list uses.
    /// </summary>
    internal async Task<IReadOnlyList<AdminMeetingRow>> MeetingsAsync(IQueryable<Session> sessions, WallClock clock)
    {
        var now = DateTime.UtcNow;
        var rows = await sessions
            .AsNoTracking()
            .Select(s => new
            {
                s.Id, s.ClassGroupId, Name = s.ClassGroup.Title ?? (IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name), Teacher = s.Teacher.User.FullName,
                s.StartUtc, s.EndUtc, s.Status,
                Marked = s.Participants.Count(p => p.Attendance != AttendanceStatus.NotMarked),
                Expected = s.ClassGroup.Members.Count(m => m.JoinedAtUtc <= s.EndUtc
                    && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc))),
                HasReport = s.Report != null
            })
            .ToListAsync();

        return [.. rows.Select(r =>
        {
            var (date, start) = clock.ToLocal(r.StartUtc);
            var (_, end) = clock.ToLocal(r.EndUtc);
            return new AdminMeetingRow(r.Id, r.ClassGroupId, r.Name, r.Teacher, date, start, end, r.Status, r.EndUtc <= now,
                r.Marked, Math.Max(r.Expected, r.Marked), r.HasReport);
        })];
    }
}
