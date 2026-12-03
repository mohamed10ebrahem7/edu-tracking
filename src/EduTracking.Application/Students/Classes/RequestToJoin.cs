using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using MediatR;

namespace EduTracking.Application.Students;

/// <summary>
/// Records a join request. A pending request does not hold a place; the teacher decides.
/// When the teacher auto-approves, the request is approved straight away through
/// <see cref="ClassGroupSupport.ApproveRequestAsync"/>.
/// </summary>
/// <param name="actingUserId">The student, or later a parent acting for them.</param>
public sealed record RequestToJoinCommand(Guid StudentId, int GroupId, string? Message, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class RequestToJoinCommandHandler(IApplicationDbContext db, ClassGroupSupport groups, StudentClassSupport shared, ISender sender) : ICommandHandler<RequestToJoinCommand, GroupResult>
{
    public async Task<GroupResult> Handle(RequestToJoinCommand query, CancellationToken cancellationToken)
    {
        var studentId = query.StudentId;
        var groupId = query.GroupId;
        var message = query.Message;
        var actingUserId = query.ActingUserId;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return GroupResult.Fail(T("Your student profile could not be found."));
        }

        var text = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        if (text?.Length > StudentClassSupport.MaxMessageLength)
        {
            return GroupResult.Fail(T("Keep the message to {0} characters.", StudentClassSupport.MaxMessageLength));
        }

        var check = await shared.CheckAsync(studentId, student.GradeLevel, groupId);
        if (check is null)
        {
            return GroupResult.Fail(T("That class is not available."));
        }

        if (check.BlockedReason is { } reason)
        {
            return GroupResult.Fail(reason);
        }

        var request = new BookingRequest
        {
            ClassGroupId = groupId,
            TeacherId = check.Class.TeacherId,
            StudentId = studentId,
            RequestedByUserId = actingUserId,
            RequestedAtUtc = DateTime.UtcNow,
            StudentMessage = text,
            Status = BookingRequestStatus.Pending
        };

        db.BookingRequests.Add(request);
        await db.SaveChangesAsync();

        if (!check.Class.AutoApproveBookings)
        {
            return GroupResult.Ok(groupId, T("Request sent. You will see the teacher's answer under My Classes."));
        }

        var approved = await groups.ApproveRequestAsync(check.Class.TeacherId, request.Id, check.Class.TeacherId);
        return approved.Succeeded
            ? GroupResult.Ok(groupId, T("You have joined the class."))
            : GroupResult.Ok(groupId, T("Request sent. The class filled up just now, so the teacher will decide."));
    }
}
