using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetStudentsPageQuery(StudentFilter Filter, string CurrentUserName) : IQuery<StudentsPageViewModel>;

internal sealed class GetStudentsPageQueryHandler(IApplicationDbContext db, StudentAdminSupport shared) : IQueryHandler<GetStudentsPageQuery, StudentsPageViewModel>
{
    public async Task<StudentsPageViewModel> Handle(GetStudentsPageQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var currentUserName = request.CurrentUserName;

        var query = StudentAdminSupport.ApplyFilters(db.Students.AsQueryable(), filter);

        var totalItems = await query.CountAsync();
        var currentPage = Math.Max(1, filter.Page);
        var (weekStart, weekEnd) = AccountManager.CurrentWeekUtc();

        var students = await query
            .OrderBy(s => s.User.FullName)
            .Skip((currentPage - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(s => new StudentRow
            {
                Id = s.UserId,
                Name = s.User.FullName,
                Email = s.User.Email,
                GradeLevel = s.GradeLevel,
                School = s.School,
                Guardians = s.Parents.Select(ps => ps.Parent.User.FullName).ToList(),
                SessionsThisWeek = db.SessionParticipants.Count(p =>
                    p.StudentId == s.UserId &&
                    p.Status == ParticipantStatus.Confirmed &&
                    p.Session.StartUtc >= weekStart &&
                    p.Session.StartUtc < weekEnd),
                AttendanceMarked = db.SessionParticipants.Count(p =>
                    p.StudentId == s.UserId && p.Attendance != AttendanceStatus.NotMarked),
                AttendanceAttended = db.SessionParticipants.Count(p =>
                    p.StudentId == s.UserId &&
                    (p.Attendance == AttendanceStatus.Present || p.Attendance == AttendanceStatus.Late)),
                Status = !s.User.IsActive
                    ? (s.User.AwaitingApproval ? AccountStatus.AwaitingApproval : AccountStatus.Inactive)
                    : s.User.MustChangePassword ? AccountStatus.Pending : AccountStatus.Active,
                IsActive = s.User.IsActive,
                IsSelfRegistered = s.User.IsSelfRegistered,
                JoinedUtc = s.User.CreatedAtUtc
            })
            .ToListAsync();

        return new StudentsPageViewModel
        {
            CurrentUserName = currentUserName,
            Students = students,
            Stats = await shared.GetStatsAsync(weekStart, weekEnd),
            Filter = filter,
            Page = new PageInfo { Current = currentPage, Size = filter.PageSize, TotalItems = totalItems }
        };
    }
}
