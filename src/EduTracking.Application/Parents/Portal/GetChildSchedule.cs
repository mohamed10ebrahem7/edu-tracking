using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using MediatR;

namespace EduTracking.Application.Parents;

public sealed record GetChildScheduleQuery(ParentHeader Header, ChildSummary Child, DateOnly? Week) : IQuery<ParentScheduleViewModel>;

internal sealed class GetChildScheduleQueryHandler(ISender sender) : IQueryHandler<GetChildScheduleQuery, ParentScheduleViewModel>
{
    public async Task<ParentScheduleViewModel> Handle(GetChildScheduleQuery request, CancellationToken cancellationToken)
    {
        var header = request.Header;
        var child = request.Child;
        var week = request.Week;
        return header.Apply(new ParentScheduleViewModel
        {
            Week = await sender.Send(new GetStudentWeekQuery(child.StudentId, week)) ?? new StudentWeekViewModel()
        }, child);
    }
}
