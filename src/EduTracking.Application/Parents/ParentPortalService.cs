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
        foreach (var child in header.Children)
        {
            var mine = await classes.GetMyClassesAsync(child.StudentId);
            var next = await schedule.GetUpcomingAsync(child.StudentId, child.TimeZoneId, 1);
            cards.Add(new ChildCard(child, schools.GetValueOrDefault(child.StudentId),
                mine?.Current.Count ?? 0, mine?.PendingCount ?? 0, next.FirstOrDefault()));
        }

        return header.Apply(new ParentHomeViewModel { Cards = cards });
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
                    .ToList()
            })
            .SingleAsync();

        return header.Apply(new ParentAccountViewModel
        {
            UserName = account.UserName ?? "",
            Email = account.Email,
            Phone = account.PhoneNumber,
            TimeZone = new Domain.Common.WallClock(account.TimeZoneId).ZoneName,
            LinkedChildren = [.. account.Links.Select(l => new LinkedChild(l.FullName, Ui.GradeLabel(l.GradeLevel), l.Relationship, l.IsPrimaryContact))]
        });
    }
}
