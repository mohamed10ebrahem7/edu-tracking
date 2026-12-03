using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using MediatR;

namespace EduTracking.Application.Students;

public sealed record GetStudentWeekQuery(Guid StudentId, DateOnly? RequestedWeek) : IQuery<StudentWeekViewModel?>;

internal sealed class GetStudentWeekQueryHandler(IApplicationDbContext db, StudentScheduleSupport shared, ISender sender) : IQueryHandler<GetStudentWeekQuery, StudentWeekViewModel?>
{
    public async Task<StudentWeekViewModel?> Handle(GetStudentWeekQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var requestedWeek = request.RequestedWeek;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var today = clock.Today();
        var weekStart = StudentScheduleSupport.Monday(requestedWeek ?? today);
        var fromUtc = clock.StartOfDayUtc(weekStart);
        var toUtc = clock.StartOfDayUtc(weekStart.AddDays(7));

        var meetings = await shared.LoadAsync(studentId, clock,
            db.Sessions.Where(s => s.StartUtc >= fromUtc && s.StartUtc < toUtc), newestFirst: false, take: null);

        var days = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = weekStart.AddDays(offset);
                return new StudentScheduleDay(date, date == today,
                    [.. meetings.Select(m => m.Meeting).Where(m => m.Date == date).OrderBy(m => m.Start)]);
            })
            .ToList();

        return student.Apply(new StudentWeekViewModel
        {
            ZoneName = clock.ZoneName,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6),
            PreviousWeekStart = weekStart.AddDays(-7),
            NextWeekStart = weekStart.AddDays(7),
            ThisWeekStart = StudentScheduleSupport.Monday(today),
            IsCurrentWeek = weekStart == StudentScheduleSupport.Monday(today),
            Days = days
        });
    }
}
