using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetExamForEditQuery(Guid TeacherId, int Id, string CurrentUserName) : IQuery<ExamFormViewModel?>;

internal sealed class GetExamForEditQueryHandler(IApplicationDbContext db, TeacherExamSupport shared) : IQueryHandler<GetExamForEditQuery, ExamFormViewModel?>
{
    public async Task<ExamFormViewModel?> Handle(GetExamForEditQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;
        var currentUserName = request.CurrentUserName;

        var exam = await db.Exams
            .AsNoTracking()
            .Where(e => e.Id == id && e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id, e.Title, e.SubjectId, e.GradeLevel, e.TotalMarks, e.PassMarks, e.ScheduledAtUtc,
                e.DurationMinutes, e.IsPublished, HasMarks = e.Attempts.Any(a => a.Score != null)
            })
            .FirstOrDefaultAsync();

        if (exam is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var local = exam.ScheduledAtUtc is { } at ? clock.ToLocal(at) : ((DateOnly, TimeOnly)?)null;

        return await shared.FillAsync(teacherId, new ExamFormViewModel
        {
            Id = exam.Id,
            Title = exam.Title,
            SubjectId = exam.SubjectId,
            GradeLevel = exam.GradeLevel,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            Date = local?.Item1,
            StartTime = local?.Item2,
            DurationMinutes = exam.DurationMinutes,
            IsPublished = exam.IsPublished,
            HasMarks = exam.HasMarks
        }, currentUserName);
    }
}
