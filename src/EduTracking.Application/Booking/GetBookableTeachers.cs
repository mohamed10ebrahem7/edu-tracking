using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

/// <summary>Active teachers who take bookings and have set working hours.</summary>
public sealed record GetBookableTeachersQuery(WallClock Viewer, int? SubjectId) : IQuery<IReadOnlyList<BookableTeacher>>;

internal sealed class GetBookableTeachersQueryHandler(IApplicationDbContext db, BookingSupport shared) : IQueryHandler<GetBookableTeachersQuery, IReadOnlyList<BookableTeacher>>
{
    public async Task<IReadOnlyList<BookableTeacher>> Handle(GetBookableTeachersQuery request, CancellationToken cancellationToken)
    {
        var viewer = request.Viewer;
        var subjectId = request.SubjectId;

        var query = db.Teachers.Where(t => t.User.IsActive && t.IsAcceptingBookings && t.WeeklyAvailability.Any(a => a.IsActive));
        if (subjectId is { } subject)
        {
            query = query.Where(t => t.Subjects.Any(s => s.SubjectId == subject));
        }

        var teachers = await query
            .AsNoTracking()
            .OrderBy(t => t.User.FullName)
            .Select(t => new
            {
                t.UserId,
                t.User.FullName,
                t.Bio,
                Subjects = t.Subjects.Where(s => s.Subject.IsActive).OrderBy(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).Select(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).ToList(),
                t.HourlyRate,
                t.MinBookingNoticeHours,
                t.AutoApproveBookings
            })
            .ToListAsync();

        var result = new List<BookableTeacher>();
        foreach (var t in teachers)
        {
            var next = await shared.NextFreeAsync(t.UserId, t.MinBookingNoticeHours, t.HourlyRate);
            result.Add(new BookableTeacher(t.UserId, t.FullName, t.Bio, t.Subjects, t.HourlyRate, t.MinBookingNoticeHours,
                t.AutoApproveBookings, next is null ? null : BookingSupport.Local(viewer, next.StartUtc)));
        }

        return result;
    }
}
