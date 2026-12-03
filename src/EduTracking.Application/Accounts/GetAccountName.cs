using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Accounts;

public sealed record GetAccountNameQuery(Guid Id) : IQuery<string?>;

internal sealed class GetAccountNameQueryHandler(IApplicationDbContext db) : IQueryHandler<GetAccountNameQuery, string?>
{
    public Task<string?> Handle(GetAccountNameQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        return db.Users.Where(u => u.Id == id).Select(u => u.FullName).FirstOrDefaultAsync();
    }
}
