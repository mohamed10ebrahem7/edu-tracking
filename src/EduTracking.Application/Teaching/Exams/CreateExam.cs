using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

public sealed record CreateExamCommand(Guid TeacherId, ExamFormViewModel Form) : ICommand<GroupResult>;

internal sealed class CreateExamCommandHandler(IApplicationDbContext db, TeacherExamSupport shared) : ICommandHandler<CreateExamCommand, GroupResult>
{
    public async Task<GroupResult> Handle(CreateExamCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;

        var (when, error) = await shared.ValidateAsync(teacherId, form);
        if (error is not null)
        {
            return GroupResult.Fail(error);
        }

        var exam = new Exam
        {
            Title = form.Title.Trim(),
            SubjectId = form.SubjectId,
            CreatedByTeacherId = teacherId,
            GradeLevel = form.GradeLevel,
            Mode = ExamMode.Offline,
            TotalMarks = form.TotalMarks,
            PassMarks = form.PassMarks,
            ScheduledAtUtc = when,
            DurationMinutes = form.DurationMinutes,
            IsPublished = form.IsPublished
        };

        db.Exams.Add(exam);
        await db.SaveChangesAsync();

        return GroupResult.Ok(exam.Id, form.IsPublished
            ? T("Exam created. Your students can see it under their upcoming exams.")
            : T("Exam saved as a draft. Students will not see it until you publish it."));
    }
}
