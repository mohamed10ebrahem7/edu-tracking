using EduTracking.Application.Common.Messaging;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>Refuses any change that would leave nobody able to sign in to the panel.</summary>
public sealed record SetAdminActiveCommand(Guid Id, bool IsActive, Guid CurrentUserId) : ICommand<AccountResult>;

internal sealed class SetAdminActiveCommandHandler(AdminUserSupport shared, ISender sender) : ICommandHandler<SetAdminActiveCommand, AccountResult>
{
    public async Task<AccountResult> Handle(SetAdminActiveCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        var isActive = request.IsActive;
        var currentUserId = request.CurrentUserId;

        if (!isActive)
        {
            if (id == currentUserId)
            {
                return AccountResult.Fail(T("You cannot deactivate your own account."));
            }

            var othersRemain = await shared.AdminUsers().AnyAsync(u => u.IsActive && u.Id != id);
            if (!othersRemain)
            {
                return AccountResult.Fail(T("At least one admin must stay active."));
            }
        }

        return await sender.Send(new SetAccountActiveCommand(id, isActive));
    }
}
