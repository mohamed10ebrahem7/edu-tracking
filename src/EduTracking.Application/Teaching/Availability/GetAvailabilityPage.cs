using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetAvailabilityPageQuery(Guid TeacherId, string CurrentUserName) : IQuery<AvailabilityPageViewModel>;

internal sealed class GetAvailabilityPageQueryHandler(IApplicationDbContext db) : IQueryHandler<GetAvailabilityPageQuery, AvailabilityPageViewModel>
{
    public async Task<AvailabilityPageViewModel> Handle(GetAvailabilityPageQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var currentUserName = request.CurrentUserName;

        var profile = await db.Teachers
            .Where(t => t.UserId == teacherId)
            .Select(t => new
            {
                t.User.TimeZoneId,
                t.HourlyRate,
                t.IsAcceptingBookings,
                t.AutoApproveBookings,
                t.MinBookingNoticeHours,
                Subjects = t.Subjects.OrderBy(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).Select(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).ToList()
            })
            .FirstOrDefaultAsync();

        var clock = new WallClock(profile?.TimeZoneId);
        var today = clock.Today();

        var windows = await db.TeacherAvailabilities
            .AsNoTracking()
            .Where(a => a.TeacherId == teacherId && a.IsActive)
            .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
            .Select(a => new WorkingHoursRow(
                a.Id,
                a.DayOfWeek,
                a.StartTime,
                a.EndTime,
                a.SlotMinutes,
                a.EffectiveFrom,
                a.EffectiveTo,
                db.ClassGroupSchedules.Count(s => s.ClassGroup.TeacherId == teacherId
                    && s.DayOfWeek == a.DayOfWeek
                    && s.StartTime >= a.StartTime
                    && s.EndTime <= a.EndTime)))
            .ToListAsync();

        var timeOff = await db.TeacherTimeOffs
            .AsNoTracking()
            .Where(o => o.TeacherId == teacherId)
            .OrderBy(o => o.StartUtc)
            .Select(o => new { o.Id, o.StartUtc, o.EndUtc, o.Reason })
            .ToListAsync();

        return new AvailabilityPageViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = profile is null || profile.Subjects.Count == 0 ? null : string.Join(", ", profile.Subjects),
            ZoneName = clock.ZoneName,
            WorkingHours = windows,
            TimeOff =
            [
                .. timeOff.Select(o => new TimeOffRow(
                    o.Id,
                    clock.ToLocal(o.StartUtc).Date,
                    // Stored end is exclusive midnight, so the last day off is the day before.
                    clock.ToLocal(o.EndUtc.AddMinutes(-1)).Date,
                    o.Reason))
            ],
            NewTimeOff = new TimeOffInput { From = today, To = today },
            HourlyRate = profile?.HourlyRate ?? 0,
            Booking = new BookingSettingsInput
            {
                IsAcceptingBookings = profile?.IsAcceptingBookings ?? true,
                AutoApproveBookings = profile?.AutoApproveBookings ?? false,
                MinBookingNoticeHours = profile?.MinBookingNoticeHours ?? 12
            }
        };
    }
}
