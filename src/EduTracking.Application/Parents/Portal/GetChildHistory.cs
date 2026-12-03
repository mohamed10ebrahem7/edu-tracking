using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record GetChildHistoryQuery(ParentHeader Header, ChildSummary Child, int Page) : IQuery<ParentHistoryViewModel>;

internal sealed class GetChildHistoryQueryHandler(ISender sender) : IQueryHandler<GetChildHistoryQuery, ParentHistoryViewModel>
{
    public async Task<ParentHistoryViewModel> Handle(GetChildHistoryQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var page = request.Page;
        return header.Apply(new ParentHistoryViewModel
        {
            History = await sender.Send(new GetStudentHistoryQuery(child.StudentId, page, ForParent: true)) ?? new StudentHistoryViewModel()
        }, child);
    }
}
