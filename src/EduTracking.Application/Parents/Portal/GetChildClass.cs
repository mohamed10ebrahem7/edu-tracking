using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

/// <summary>Null when the class is not one the child could see (another grade, or gone).</summary>
public sealed record GetChildClassQuery(ParentHeader Header, ChildSummary Child, int GroupId) : IQuery<ParentClassViewModel?>;

internal sealed class GetChildClassQueryHandler(ISender sender) : IQueryHandler<GetChildClassQuery, ParentClassViewModel?>
{
    public async Task<ParentClassViewModel?> Handle(GetChildClassQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var groupId = request.GroupId;
        return await sender.Send(new GetClassDetailQuery(child.StudentId, groupId)) is { } detail
            ? header.Apply(new ParentClassViewModel { Class = detail }, child)
            : null;
    }
}
