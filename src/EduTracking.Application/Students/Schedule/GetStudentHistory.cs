using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using MediatR;

namespace EduTracking.Application.Students;

/// <param name="forParent">
/// True when a parent is looking: the teacher's rating and comment are left out where the
/// teacher chose that parents should not see them. Attendance is always shown.
/// </param>
public sealed record GetStudentHistoryQuery(Guid StudentId, int Page, bool ForParent = false) : IQuery<StudentHistoryViewModel?>;

internal sealed class GetStudentHistoryQueryHandler(IApplicationDbContext db, StudentScheduleSupport shared, ISender sender) : IQueryHandler<GetStudentHistoryQuery, StudentHistoryViewModel?>
{
    public async Task<StudentHistoryViewModel?> Handle(GetStudentHistoryQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var page = request.Page;
        var forParent = request.ForParent;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        page = Math.Max(1, page);
        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;

        var entries = await shared.LoadAsync(studentId, clock,
            db.Sessions.Where(s => s.StartUtc < now), newestFirst: true,
            take: StudentHistoryViewModel.PageSize + 1, skip: (page - 1) * StudentHistoryViewModel.PageSize, forParent: forParent);

        return student.Apply(new StudentHistoryViewModel
        {
            ZoneName = clock.ZoneName,
            Page = page,
            HasMore = entries.Count > StudentHistoryViewModel.PageSize,
            Entries = [.. entries.Take(StudentHistoryViewModel.PageSize)]
        });
    }
}
