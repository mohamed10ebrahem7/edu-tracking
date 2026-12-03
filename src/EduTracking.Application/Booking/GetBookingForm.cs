using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;

namespace EduTracking.Application.Booking;

/// <summary>The confirmation step; null when the slot is not (or no longer) free.</summary>
public sealed record GetBookingFormQuery(Guid TeacherId, DateTime StartUtc, WallClock Viewer) : IQuery<BookingFormView?>;

internal sealed class GetBookingFormQueryHandler(BookingSupport shared) : IQueryHandler<GetBookingFormQuery, BookingFormView?>
{
    public async Task<BookingFormView?> Handle(GetBookingFormQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var startUtc = request.StartUtc;
        var viewer = request.Viewer;

        var view = await shared.GetSlotsAsync(teacherId, viewer, viewer.ToLocal(startUtc).Date);
        var slot = view?.Days.SelectMany(d => d.Slots).FirstOrDefault(s => s.StartUtc == startUtc);
        return view is null || slot is null
            ? null
            : new BookingFormView { Teacher = view.Teacher, Slot = slot, Subjects = view.SubjectChoices, ZoneName = view.ZoneName };
    }
}
