using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record LeaveClassForChildCommand(ParentHeader Header, ChildSummary Child, int GroupId) : ICommand<Teaching.GroupResult>;

internal sealed class LeaveClassForChildCommandHandler(ISender sender) : ICommandHandler<LeaveClassForChildCommand, Teaching.GroupResult>
{
    public Task<Teaching.GroupResult> Handle(LeaveClassForChildCommand request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var groupId = request.GroupId;
        return sender.Send(new LeaveClassCommand(child.StudentId, groupId, header.ParentId));
    }
}
