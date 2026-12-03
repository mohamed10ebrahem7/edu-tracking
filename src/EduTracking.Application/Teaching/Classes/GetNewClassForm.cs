using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

/// <summary>Prefilled from the free cell the teacher clicked, when they came that way.</summary>
public sealed record GetNewClassFormQuery(Guid TeacherId, DateOnly? Date, TimeOnly? Start, TimeOnly? End, string CurrentUserName) : IQuery<ClassGroupFormViewModel>;

internal sealed class GetNewClassFormQueryHandler(ClassGroupSupport shared) : IQueryHandler<GetNewClassFormQuery, ClassGroupFormViewModel>
{
    public async Task<ClassGroupFormViewModel> Handle(GetNewClassFormQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var date = request.Date;
        var start = request.Start;
        var end = request.End;
        var currentUserName = request.CurrentUserName;

        var clock = await shared.ClockAsync(teacherId);
        var today = clock.Today();
        var first = date ?? today;

        var form = new ClassGroupFormViewModel
        {
            StartDate = first,
            EndDate = first.AddDays(27),
            Days = ClassGroupFormViewModel.EmptyWeek()
        };

        if (date is not null && start is not null && end is not null)
        {
            var day = form.Days.First(d => d.DayOfWeek == date.Value.DayOfWeek);
            day.Selected = true;
            day.StartTime = start;
            day.EndTime = end;
        }

        return await shared.FillChoicesAsync(teacherId, form, currentUserName);
    }
}
