using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetTeachersPageQuery(TeacherFilter Filter, string CurrentUserName) : IQuery<TeachersPageViewModel>;

internal sealed class GetTeachersPageQueryHandler(IApplicationDbContext db, TeacherAdminSupport shared) : IQueryHandler<GetTeachersPageQuery, TeachersPageViewModel>
{
    public async Task<TeachersPageViewModel> Handle(GetTeachersPageQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var currentUserName = request.CurrentUserName;

        var query = TeacherAdminSupport.ApplyFilters(db.Teachers.AsQueryable(), filter);

        var totalItems = await query.CountAsync();
        var currentPage = Math.Max(1, filter.Page);
        var (weekStart, weekEnd) = AccountManager.CurrentWeekUtc();

        var teachers = await query
            .OrderBy(t => t.User.FullName)
            .Skip((currentPage - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(t => new TeacherRow
            {
                Id = t.UserId,
                Name = t.User.FullName,
                Email = t.User.Email,
                Phone = t.User.PhoneNumber,
                Subjects = t.Subjects.Select(ts => IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name).ToList(),
                HourlyRate = t.HourlyRate,
                Students = db.SessionParticipants
                    .Where(p => p.Session.TeacherId == t.UserId && p.Status == ParticipantStatus.Confirmed)
                    .Select(p => p.StudentId)
                    .Distinct()
                    .Count(),
                SessionsThisWeek = db.Sessions
                    .Count(s => s.TeacherId == t.UserId && s.StartUtc >= weekStart && s.StartUtc < weekEnd),
                Status = !t.User.IsActive
                    ? (t.User.AwaitingApproval ? AccountStatus.AwaitingApproval : AccountStatus.Inactive)
                    : t.User.MustChangePassword ? AccountStatus.Pending : AccountStatus.Active,
                AcceptingBookings = t.IsAcceptingBookings,
                IsActive = t.User.IsActive,
                JoinedUtc = t.User.CreatedAtUtc
            })
            .ToListAsync();

        return new TeachersPageViewModel
        {
            CurrentUserName = currentUserName,
            Teachers = teachers,
            Subjects = await shared.GetSubjectOptionsAsync(),
            Stats = await shared.GetStatsAsync(),
            Filter = filter,
            Page = new PageInfo { Current = currentPage, Size = filter.PageSize, TotalItems = totalItems }
        };
    }
}
