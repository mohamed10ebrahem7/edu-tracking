using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record GetChildCatalogQuery(ParentHeader Header, ChildSummary Child, ClassCatalogFilter Filter) : IQuery<ParentCatalogViewModel>;

internal sealed class GetChildCatalogQueryHandler(ISender sender) : IQueryHandler<GetChildCatalogQuery, ParentCatalogViewModel>
{
    public async Task<ParentCatalogViewModel> Handle(GetChildCatalogQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var filter = request.Filter;
        return header.Apply(new ParentCatalogViewModel
        {
            Catalog = await sender.Send(new GetClassCatalogQuery(child.StudentId, filter)) ?? new ClassCatalogViewModel()
        }, child);
    }
}
