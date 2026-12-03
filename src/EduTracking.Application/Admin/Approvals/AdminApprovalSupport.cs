using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>Approving or declining accounts that signed up while the school requires approval.</summary>
public sealed class AdminApprovalSupport(IApplicationDbContext db)
{
    public Task<int> CountAsync() => db.Users.CountAsync(u => u.AwaitingApproval);
}
