using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;

namespace EduTracking.Application.Booking;

/// <summary>Null when the teacher does not exist, is inactive, or is not taking bookings.</summary>
public sealed record GetTeacherSlotsQuery(Guid TeacherId, WallClock Viewer, DateOnly? Week) : IQuery<TeacherSlotsView?>;

internal sealed class GetTeacherSlotsQueryHandler(BookingSupport shared) : IQueryHandler<GetTeacherSlotsQuery, TeacherSlotsView?>
{
    public Task<TeacherSlotsView?> Handle(GetTeacherSlotsQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var viewer = request.Viewer;
        var week = request.Week;
        return shared.GetSlotsAsync(teacherId, viewer, week);
    }
}
