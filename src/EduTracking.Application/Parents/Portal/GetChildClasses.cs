using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record GetChildClassesQuery(ParentHeader Header, ChildSummary Child) : IQuery<ParentClassesViewModel>;

internal sealed class GetChildClassesQueryHandler(ISender sender) : IQueryHandler<GetChildClassesQuery, ParentClassesViewModel>
{
    public async Task<ParentClassesViewModel> Handle(GetChildClassesQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        return header.Apply(new ParentClassesViewModel
        {
            Classes = await sender.Send(new GetMyClassesQuery(child.StudentId)) ?? new MyClassesViewModel(),
            ParentId = header.ParentId
        }, child);
    }
}
