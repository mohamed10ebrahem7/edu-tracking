using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminClassesQuery(ClassFilter Filter, string CurrentUserName) : IQuery<AdminClassesViewModel>;

internal sealed class GetAdminClassesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetAdminClassesQuery, AdminClassesViewModel>
{
    public async Task<AdminClassesViewModel> Handle(GetAdminClassesQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var currentUserName = request.CurrentUserName;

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
}
