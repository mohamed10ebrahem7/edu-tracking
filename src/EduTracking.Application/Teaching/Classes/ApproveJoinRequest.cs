using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

public sealed record ApproveJoinRequestCommand(Guid TeacherId, long RequestId, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class ApproveJoinRequestCommandHandler(ClassGroupSupport shared) : ICommandHandler<ApproveJoinRequestCommand, GroupResult>
{
    public Task<GroupResult> Handle(ApproveJoinRequestCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var requestId = request.RequestId;
        var actingUserId = request.ActingUserId;
        return shared.ApproveRequestAsync(teacherId, requestId, actingUserId);
    }
}
