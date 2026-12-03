using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record GetChildReportQuery(ParentHeader Header, ChildSummary Child) : IQuery<ParentReportViewModel>;

internal sealed class GetChildReportQueryHandler(ISender sender) : IQueryHandler<GetChildReportQuery, ParentReportViewModel>
{
    public async Task<ParentReportViewModel> Handle(GetChildReportQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        return header.Apply(new ParentReportViewModel
        {
            Report = await sender.Send(new GetStudentReportQuery(child.StudentId, ForParent: true)) ?? new StudentReportViewModel()
        }, child);
    }
}
