using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

public sealed record GetParentAccountQuery(Guid ParentId) : IQuery<ParentAccountViewModel?>;

internal sealed class GetParentAccountQueryHandler(IApplicationDbContext db, ParentPortalSupport shared) : IQueryHandler<GetParentAccountQuery, ParentAccountViewModel?>
{
    public async Task<ParentAccountViewModel?> Handle(GetParentAccountQuery request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;

        if (await shared.GetHeaderAsync(parentId) is not { } header)
        {
            return null;
        }

        var account = await db.Parents
            .AsNoTracking()
            .Where(p => p.UserId == parentId)
            .Select(p => new
            {
                p.User.UserName,
                p.User.Email,
                p.User.PhoneNumber,
                p.User.TimeZoneId,
                Links = p.Children
                    .Where(c => c.Student.User.IsActive)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => new { c.Student.User.FullName, c.Student.GradeLevel, c.Relationship, c.IsPrimaryContact })
                    .ToList(),
                Waiting = p.Children
                    .Where(c => c.Student.User.AwaitingApproval)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => c.Student.User.FullName)
                    .ToList()
            })
            .SingleAsync();

        return header.Apply(new ParentAccountViewModel
        {
            UserName = account.UserName ?? "",
            Email = account.Email,
            Phone = account.PhoneNumber,
            TimeZone = new Domain.Common.WallClock(account.TimeZoneId).ZoneName,
            ChildrenAwaitingApproval = account.Waiting,
            LinkedChildren = [.. account.Links.Select(l => new LinkedChild(l.FullName, Ui.GradeLabel(l.GradeLevel), l.Relationship, l.IsPrimaryContact))]
        });
    }
}
