using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetTeacherWeekQuery(Guid TeacherId, DateOnly? RequestedWeek, string CurrentUserName) : IQuery<ScheduleWeekViewModel>;

internal sealed class GetTeacherWeekQueryHandler(IApplicationDbContext db, TeacherScheduleSupport shared) : IQueryHandler<GetTeacherWeekQuery, ScheduleWeekViewModel>
{
    public async Task<ScheduleWeekViewModel> Handle(GetTeacherWeekQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var requestedWeek = request.RequestedWeek;
        var currentUserName = request.CurrentUserName;

        var profile = await db.Teachers
            .Where(t => t.UserId == teacherId)
            .Select(t => new
            {
                t.User.TimeZoneId,
                Subjects = t.Subjects.OrderBy(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).Select(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).ToList()
            })
            .FirstOrDefaultAsync();

        var clock = new WallClock(profile?.TimeZoneId);
        var today = clock.Today();
        var weekStart = TeacherScheduleSupport.Monday(requestedWeek ?? today);
        var weekEnd = weekStart.AddDays(6);

        var fromUtc = clock.StartOfDayUtc(weekStart);
        var toUtc = clock.StartOfDayUtc(weekStart.AddDays(7));

        var occurrences = await shared.LoadOccurrencesAsync(teacherId, fromUtc, toUtc);
        var windows = await shared.LoadWorkingHoursAsync(teacherId, weekStart, weekEnd);
        var timeOff = await shared.LoadTimeOffAsync(teacherId, fromUtc, toUtc);

        var days = new List<ScheduleDay>(7);
        var pieces = new List<List<ScheduleCell>>(7);

        for (var offset = 0; offset < 7; offset++)
        {
            var date = weekStart.AddDays(offset);
            days.Add(new ScheduleDay(date, date == today));
            pieces.Add(TeacherScheduleSupport.BuildDay(date, clock, occurrences, windows, timeOff));
        }

        var rows = TeacherScheduleSupport.BuildRows(pieces, windows, weekStart);

        return new ScheduleWeekViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = profile is null || profile.Subjects.Count == 0 ? null : string.Join(", ", profile.Subjects),
            WeekStart = weekStart,
            WeekEnd = weekEnd,
            PreviousWeekStart = weekStart.AddDays(-7),
            NextWeekStart = weekStart.AddDays(7),
            ThisWeekStart = TeacherScheduleSupport.Monday(today),
            IsCurrentWeek = weekStart == TeacherScheduleSupport.Monday(today),
            ZoneName = clock.ZoneName,
            HasWorkingHours = windows.Count > 0,
            Days = days,
            Rows = rows,
            Stats = TeacherScheduleSupport.BuildStats(pieces, days, today)
        };
    }
}
