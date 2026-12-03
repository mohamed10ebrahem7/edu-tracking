using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record UpdateParentCommand(ParentFormViewModel Form) : ICommand<AccountResult>;

internal sealed class UpdateParentCommandHandler(IApplicationDbContext db, AccountManager accounts, ParentAdminSupport shared) : ICommandHandler<UpdateParentCommand, AccountResult>
{
    public async Task<AccountResult> Handle(UpdateParentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var parent = await db.Parents
            .Include(p => p.User)
            .Include(p => p.Children)
            .FirstOrDefaultAsync(p => p.UserId == form.Id);

        if (parent is null)
        {
            return AccountResult.Fail(T("That parent no longer exists."));
        }

        return await accounts.InTransactionAsync(async () =>
        {
            parent.User.FullName = form.FullName.Trim();
            parent.User.PhoneNumber = form.Phone;

            var emailError = await accounts.UpdateEmailAsync(parent.User, form.Email);
            if (emailError is not null)
            {
                return AccountResult.Fail(emailError);
            }

            // Children that lose this parent still need their contact of record rechecked.
            var affected = parent.Children.Select(c => c.StudentId).Union(form.StudentIds).ToList();
            shared.SyncChildren(parent, form);

            await db.SaveChangesAsync();
            await shared.SetPrimaryContactsAsync(affected, parent.UserId, form.IsPrimaryContact);

            return AccountResult.Ok();
        });
    }
}
