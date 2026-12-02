using EduTracking.Application.Students;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

/// <summary>
/// The parent portal's entry point. A parent sees only the active children an admin linked
/// to them; every child page resolves its child through <see cref="ParentHeader.Resolve"/>.
/// </summary>
public class ParentPortalService(
    IApplicationDbContext db,
    StudentClassService classes,
    StudentScheduleService schedule,
    StudentReportService reports)
{
    /// <summary>Null when the account has no parent profile or has been deactivated.</summary>
    public async Task<ParentHeader?> GetHeaderAsync(Guid parentId)
    {
        var parent = await db.Parents
            .AsNoTracking()
            .Where(p => p.UserId == parentId && p.User.IsActive)
            .Select(p => new
            {
                p.User.FullName,
                p.User.TimeZoneId,
                Children = p.Children
                    .Where(c => c.Student.User.IsActive)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => new ChildSummary(c.StudentId, c.Student.User.FullName, c.Student.GradeLevel, c.Relationship,
                        c.Student.User.TimeZoneId))
                    .ToList()
            })
            .FirstOrDefaultAsync();

        return parent is null ? null : new ParentHeader(parentId, parent.FullName, parent.TimeZoneId, parent.Children);
    }

    public async Task<ParentHomeViewModel?> GetHomeAsync(Guid parentId)
    {
        if (await GetHeaderAsync(parentId) is not { } header)
        {
            return null;
        }

        var schools = await db.Students
            .Where(s => header.Children.Select(c => c.StudentId).Contains(s.UserId))
            .Select(s => new { s.UserId, s.School })
            .ToDictionaryAsync(s => s.UserId, s => s.School);

        var cards = new List<ChildCard>();
        var upcoming = new List<FamilyItem<StudentMeeting>>();
        var pending = new List<FamilyItem<MyRequestRow>>();
        var results = new List<FamilyItem<ExamResultRow>>();
        var absences = new List<FamilyItem<StudentMeeting>>();
        var meetingsThisWeek = 0;

        foreach (var child in header.Children)
        {
            var mine = await classes.GetMyClassesAsync(child.StudentId);
            var next = await schedule.GetUpcomingAsync(child.StudentId, child.TimeZoneId, 5);
            var week = await schedule.GetWeekAsync(child.StudentId, null);
            var history = await schedule.GetHistoryAsync(child.StudentId, 1, forParent: true);
            var (_, released) = await reports.GetSummaryAsync(child.StudentId, child.TimeZoneId, forParent: true);

            cards.Add(new ChildCard(child, schools.GetValueOrDefault(child.StudentId),
                mine?.Current.Count ?? 0, mine?.PendingCount ?? 0, next.FirstOrDefault()));

            upcoming.AddRange(next.Select(m => new FamilyItem<StudentMeeting>(child, m)));
            pending.AddRange((mine?.Requests ?? [])
                .Where(r => r.Status == BookingRequestStatus.Pending)
                .Select(r => new FamilyItem<MyRequestRow>(child, r)));
            results.AddRange(released.Take(5).Select(r => new FamilyItem<ExamResultRow>(child, r)));
            meetingsThisWeek += week?.MeetingCount ?? 0;

            var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-ParentHomeViewModel.AbsenceWindowDays));
            absences.AddRange((history?.Entries ?? [])
                .Select(e => e.Meeting)
                .Where(m => m.Attendance == AttendanceStatus.Absent && m.Date >= since)
                .Select(m => new FamilyItem<StudentMeeting>(child, m)));
        }

        return header.Apply(new ParentHomeViewModel
        {
            Cards = cards,
            Upcoming = [.. upcoming.OrderBy(u => u.Item.Date).ThenBy(u => u.Item.Start).Take(6)],
            Pending = [.. pending.OrderByDescending(p => p.Item.RequestedAtUtc)],
            Results = [.. results.OrderByDescending(r => r.Item.TakenOnLocal).Take(5)],
            Absences = [.. absences.OrderByDescending(a => a.Item.Date)],
            Stats =
            [
                new(N("Children"), header.Children.Count.ToString(), null, "bi-people", "purple"),
                new(N("Classes this week"), meetingsThisWeek.ToString(), null, "bi-calendar-week", "blue"),
                new(N("Waiting for an answer"), pending.Count.ToString(), pending.Count == 0 ? null : T("Join requests"), "bi-hourglass-split", "orange"),
                new(N("Recent absences"), absences.Count.ToString(), T("Last {0} days", ParentHomeViewModel.AbsenceWindowDays),
                    "bi-exclamation-circle", absences.Count == 0 ? "green" : "red")
            ]
        });
    }

    // ---------- one child ----------

    public async Task<ParentScheduleViewModel> GetScheduleAsync(ParentHeader header, ChildSummary child, DateOnly? week) =>
        header.Apply(new ParentScheduleViewModel
        {
            Week = await schedule.GetWeekAsync(child.StudentId, week) ?? new StudentWeekViewModel()
        }, child);

    public async Task<ParentHistoryViewModel> GetHistoryAsync(ParentHeader header, ChildSummary child, int page) =>
        header.Apply(new ParentHistoryViewModel
        {
            History = await schedule.GetHistoryAsync(child.StudentId, page, forParent: true) ?? new StudentHistoryViewModel()
        }, child);

    public async Task<ParentReportViewModel> GetReportAsync(ParentHeader header, ChildSummary child) =>
        header.Apply(new ParentReportViewModel
        {
            Report = await reports.GetAsync(child.StudentId, forParent: true) ?? new StudentReportViewModel()
        }, child);

    public async Task<ParentClassesViewModel> GetClassesAsync(ParentHeader header, ChildSummary child) =>
        header.Apply(new ParentClassesViewModel
        {
            Classes = await classes.GetMyClassesAsync(child.StudentId) ?? new MyClassesViewModel(),
            ParentId = header.ParentId
        }, child);

    public async Task<ParentCatalogViewModel> GetCatalogAsync(ParentHeader header, ChildSummary child, ClassCatalogFilter filter) =>
        header.Apply(new ParentCatalogViewModel
        {
            Catalog = await classes.GetCatalogAsync(child.StudentId, filter) ?? new ClassCatalogViewModel()
        }, child);

    /// <summary>Null when the class is not one the child could see (another grade, or gone).</summary>
    public async Task<ParentClassViewModel?> GetClassAsync(ParentHeader header, ChildSummary child, int groupId) =>
        await classes.GetClassAsync(child.StudentId, groupId) is { } detail
            ? header.Apply(new ParentClassViewModel { Class = detail }, child)
            : null;

    // Requests and leaving go through the student's own services, with the parent recorded
    // as the person acting, so the teacher's side sees exactly the same thing.

    public Task<Teaching.GroupResult> RequestToJoinAsync(ParentHeader header, ChildSummary child, int groupId, string? message) =>
        classes.RequestToJoinAsync(child.StudentId, groupId, message, header.ParentId);

    public Task<Teaching.GroupResult> WithdrawRequestAsync(ParentHeader header, ChildSummary child, long requestId) =>
        classes.WithdrawRequestAsync(child.StudentId, requestId, header.ParentId);

    public Task<Teaching.GroupResult> LeaveClassAsync(ParentHeader header, ChildSummary child, int groupId) =>
        classes.LeaveClassAsync(child.StudentId, groupId, header.ParentId);

    public async Task<ParentAccountViewModel?> GetAccountAsync(Guid parentId)
    {
        if (await GetHeaderAsync(parentId) is not { } header)
        {
            return null;
        }

        var account = await db.Parents
            .AsNoTracking()
            .Where(p => p.UserId == parentId)
            .Select(p => new
            {
                p.User.UserName,
                p.User.Email,
                p.User.PhoneNumber,
                p.User.TimeZoneId,
                Links = p.Children
                    .Where(c => c.Student.User.IsActive)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => new { c.Student.User.FullName, c.Student.GradeLevel, c.Relationship, c.IsPrimaryContact })
                    .ToList(),
                Waiting = p.Children
                    .Where(c => c.Student.User.AwaitingApproval)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => c.Student.User.FullName)
                    .ToList()
            })
            .SingleAsync();

        return header.Apply(new ParentAccountViewModel
        {
            UserName = account.UserName ?? "",
            Email = account.Email,
            Phone = account.PhoneNumber,
            TimeZone = new Domain.Common.WallClock(account.TimeZoneId).ZoneName,
            ChildrenAwaitingApproval = account.Waiting,
            LinkedChildren = [.. account.Links.Select(l => new LinkedChild(l.FullName, Ui.GradeLabel(l.GradeLevel), l.Relationship, l.IsPrimaryContact))]
        });
    }
}
