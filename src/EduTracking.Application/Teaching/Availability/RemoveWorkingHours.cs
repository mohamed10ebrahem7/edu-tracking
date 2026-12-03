using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Refused while a class still sits inside the window: the classes would be left
/// outside the teacher's own working hours with no way to explain why.
/// </summary>
public sealed record RemoveWorkingHoursCommand(Guid TeacherId, int Id) : ICommand<GroupResult>;

internal sealed class RemoveWorkingHoursCommandHandler(IApplicationDbContext db) : ICommandHandler<RemoveWorkingHoursCommand, GroupResult>
{
    public async Task<GroupResult> Handle(RemoveWorkingHoursCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;

        var window = await db.TeacherAvailabilities
            .FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacherId);

        if (window is null)
        {
            return GroupResult.Fail(T("Those working hours no longer exist."));
        }

        var used = await db.ClassGroupSchedules.AnyAsync(s => s.ClassGroup.TeacherId == teacherId
            && s.DayOfWeek == window.DayOfWeek
            && s.StartTime >= window.StartTime
            && s.EndTime <= window.EndTime);

        if (used)
        {
            return GroupResult.Fail(T("A class is scheduled inside these hours. Move or delete the class first."));
        }

        db.TeacherAvailabilities.Remove(window);
        await db.SaveChangesAsync();

        return GroupResult.Ok(notice: T("Working hours removed."));
    }
}
