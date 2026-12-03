using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>The teacher's own private-booking rules. The hourly rate stays with the school.</summary>
public sealed record SaveBookingSettingsCommand(Guid TeacherId, BookingSettingsInput Input) : ICommand<GroupResult>;

internal sealed class SaveBookingSettingsCommandHandler(IApplicationDbContext db) : ICommandHandler<SaveBookingSettingsCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SaveBookingSettingsCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var input = request.Input;

        if (input.MinBookingNoticeHours is < 0 or > BookingSettingsInput.MaxNoticeHours)
        {
            return GroupResult.Fail(T("Notice must be between 0 and {0} hours.", BookingSettingsInput.MaxNoticeHours));
        }

        var teacher = await db.Teachers.FirstOrDefaultAsync(t => t.UserId == teacherId);
        if (teacher is null)
        {
            return GroupResult.Fail(T("Your teacher profile could not be found."));
        }

        teacher.IsAcceptingBookings = input.IsAcceptingBookings;
        teacher.AutoApproveBookings = input.AutoApproveBookings;
        teacher.MinBookingNoticeHours = input.MinBookingNoticeHours;
        await db.SaveChangesAsync();

        return GroupResult.Ok(0, input.IsAcceptingBookings
            ? T("Booking settings saved.")
            : T("Booking settings saved. Students and parents cannot book private sessions with you until you turn bookings back on."));
    }
}
