using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminForEditQuery(Guid Id) : IQuery<AdminFormViewModel?>;

internal sealed class GetAdminForEditQueryHandler(AdminUserSupport shared) : IQueryHandler<GetAdminForEditQuery, AdminFormViewModel?>
{
    public Task<AdminFormViewModel?> Handle(GetAdminForEditQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        return shared.AdminUsers()
            .Where(u => u.Id == id)
            .Select(u => new AdminFormViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                UserName = u.UserName!,
                Email = u.Email,
                Phone = u.PhoneNumber
            })
            .FirstOrDefaultAsync();
    }
}
