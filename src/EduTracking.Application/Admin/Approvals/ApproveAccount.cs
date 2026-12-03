using EduTracking.Application.Common.Messaging;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>Activates a waiting account so it can sign in.</summary>
public sealed record ApproveAccountCommand(Guid Id) : ICommand<AccountResult>;

internal sealed class ApproveAccountCommandHandler(IApplicationDbContext db, ISender sender) : ICommandHandler<ApproveAccountCommand, AccountResult>
{
    public async Task<AccountResult> Handle(ApproveAccountCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        if (!await db.Users.AnyAsync(u => u.Id == id && u.AwaitingApproval))
        {
            return AccountResult.Fail(T("That account is not waiting for approval."));
        }

        return await sender.Send(new SetAccountActiveCommand(id, true));
    }
}
