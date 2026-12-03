using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

/// <summary>
/// A parent books one session for some of their own children: each child takes a place
/// and the parent pays the per-student price for each. Children need not accept, and only
/// children linked to this parent can be booked.
/// </summary>
public sealed record BookForChildrenCommand(Guid ParentId, Guid TeacherId, DateTime StartUtc, int SubjectId, IReadOnlyList<Guid> ChildIds, string? Message) : ICommand<BookingResult>;

internal sealed class BookForChildrenCommandHandler(IApplicationDbContext db, BookingSupport shared) : ICommandHandler<BookForChildrenCommand, BookingResult>
{
    public async Task<BookingResult> Handle(BookForChildrenCommand request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;
        var teacherId = request.TeacherId;
        var startUtc = request.StartUtc;
        var subjectId = request.SubjectId;
        var childIds = request.ChildIds;
        var message = request.Message;

        var chosen = childIds.Distinct().ToList();
        if (chosen.Count == 0)
        {
            return BookingResult.Fail(T("Choose at least one child."));
        }

        var linked = await db.Parents
            .Where(p => p.UserId == parentId && p.User.IsActive)
            .SelectMany(p => p.Children)
            .Where(c => c.Student.User.IsActive)
            .Select(c => c.StudentId)
            .ToListAsync();
        if (chosen.Any(id => !linked.Contains(id)))
        {
            return BookingResult.Fail(T("You can only book for your own children."));
        }

        return await shared.BookAsync(new BookingCommand(teacherId, startUtc, subjectId, chosen, parentId, message));
    }
}
