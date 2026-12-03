using EduTracking.Application.Common.Messaging;
using MediatR;

namespace EduTracking.Application.Admin;

/// <summary>
/// Resetting your own password would hand you a temporary one and end your session,
/// so it is only allowed for other admins.
/// </summary>
public sealed record ResetAdminPasswordCommand(Guid Id, Guid CurrentUserId) : ICommand<AccountResult>;

internal sealed class ResetAdminPasswordCommandHandler(ISender sender) : ICommandHandler<ResetAdminPasswordCommand, AccountResult>
{
    public Task<AccountResult> Handle(ResetAdminPasswordCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        var currentUserId = request.CurrentUserId;
        return id == currentUserId
            ? Task.FromResult(AccountResult.Fail(T("You cannot reset your own password here.")))
            : sender.Send(new ResetAccountPasswordCommand(id));
    }
}
