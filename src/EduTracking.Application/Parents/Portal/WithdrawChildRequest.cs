using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record WithdrawChildRequestCommand(ParentHeader Header, ChildSummary Child, long RequestId) : ICommand<Teaching.GroupResult>;

internal sealed class WithdrawChildRequestCommandHandler(ISender sender) : ICommandHandler<WithdrawChildRequestCommand, Teaching.GroupResult>
{
    public Task<Teaching.GroupResult> Handle(WithdrawChildRequestCommand request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var requestId = request.RequestId;
        return sender.Send(new WithdrawJoinRequestCommand(child.StudentId, requestId, header.ParentId));
    }
}
