using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record RequestJoinForChildCommand(ParentHeader Header, ChildSummary Child, int GroupId, string? Message) : ICommand<Teaching.GroupResult>;

internal sealed class RequestJoinForChildCommandHandler(ISender sender) : ICommandHandler<RequestJoinForChildCommand, Teaching.GroupResult>
{
    public Task<Teaching.GroupResult> Handle(RequestJoinForChildCommand request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var groupId = request.GroupId;
        var message = request.Message;
        return sender.Send(new RequestToJoinCommand(child.StudentId, groupId, message, header.ParentId));
    }
}
