using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Booking;

/// <summary>
/// Books a free slot as a private session for the given students. The session is created
/// through the teacher's own <see cref="CreateClassCommand"/>, which checks working
/// hours, overlaps and time off again, and the slot's unique index stops two people taking the
/// same time. Each student gets a join request; teachers who auto-approve confirm at once.
/// </summary>
public sealed record BookPrivateSessionCommand(BookingCommand Command) : ICommand<BookingResult>;

internal sealed class BookPrivateSessionCommandHandler(BookingSupport shared) : ICommandHandler<BookPrivateSessionCommand, BookingResult>
{
    public Task<BookingResult> Handle(BookPrivateSessionCommand request, CancellationToken cancellationToken)
    {
        var command = request.Command;
        return shared.BookAsync(command);
    }
}
