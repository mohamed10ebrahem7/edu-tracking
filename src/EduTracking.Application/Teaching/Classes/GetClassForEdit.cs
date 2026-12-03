using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetClassForEditQuery(Guid TeacherId, int Id, string CurrentUserName) : IQuery<ClassGroupFormViewModel?>;

internal sealed class GetClassForEditQueryHandler(IApplicationDbContext db, ClassGroupSupport shared) : IQueryHandler<GetClassForEditQuery, ClassGroupFormViewModel?>
{
    public async Task<ClassGroupFormViewModel?> Handle(GetClassForEditQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;
        var currentUserName = request.CurrentUserName;

        var group = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.Id == id && g.TeacherId == teacherId)
            .Select(g => new
            {
                g.Id,
                g.SubjectId,
                g.GradeLevel,
                g.Kind,
                g.Title,
                g.MaxStudents,
                g.MembersCount,
                g.StartDate,
                g.EndDate,
                g.RepeatsWeekly,
                g.IsOpenForEnrollment,
                Schedule = g.Schedule.Select(s => new { s.DayOfWeek, s.StartTime, s.EndTime }).ToList()
            })
            .FirstOrDefaultAsync();

        if (group is null)
        {
            return null;
        }

        var form = new ClassGroupFormViewModel
        {
            Id = group.Id,
            SubjectId = group.SubjectId,
            GradeLevel = group.GradeLevel,
            Kind = group.Kind,
            Title = group.Title,
            MaxStudents = group.MaxStudents,
            StartDate = group.StartDate,
            EndDate = group.EndDate,
            RepeatsWeekly = group.RepeatsWeekly,
            IsOpenForEnrollment = group.IsOpenForEnrollment,
            HasMembers = group.MembersCount > 0,
            Days = ClassGroupFormViewModel.EmptyWeek()
        };

        foreach (var row in group.Schedule)
        {
            var day = form.Days.First(d => d.DayOfWeek == row.DayOfWeek);
            day.Selected = true;
            day.StartTime = row.StartTime;
            day.EndTime = row.EndTime;
        }

        return await shared.FillChoicesAsync(teacherId, form, currentUserName);
    }
}
