using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Parents;

/// <summary>Null when the account has no parent profile or has been deactivated.</summary>
public sealed record GetParentHeaderQuery(Guid ParentId) : IQuery<ParentHeader?>;

internal sealed class GetParentHeaderQueryHandler(ParentPortalSupport shared) : IQueryHandler<GetParentHeaderQuery, ParentHeader?>
{
    public Task<ParentHeader?> Handle(GetParentHeaderQuery request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;
        return shared.GetHeaderAsync(parentId);
    }
}
