using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record UpdateExamCommand(Guid TeacherId, ExamFormViewModel Form) : ICommand<GroupResult>;

internal sealed class UpdateExamCommandHandler(IApplicationDbContext db, TeacherExamSupport shared) : ICommandHandler<UpdateExamCommand, GroupResult>
{
    public async Task<GroupResult> Handle(UpdateExamCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;

        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == form.Id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail(T("That exam no longer exists."));
        }

        var (when, error) = await shared.ValidateAsync(teacherId, form);
        if (error is not null)
        {
            return GroupResult.Fail(error);
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id && a.Score != null))
        {
            if (form.TotalMarks != exam.TotalMarks || form.PassMarks != exam.PassMarks
                || form.SubjectId != exam.SubjectId || form.GradeLevel != exam.GradeLevel)
            {
                return GroupResult.Fail(T("Marks have been entered, so the subject, grade, total and pass mark can no longer change."));
            }

            if (!form.IsPublished)
            {
                return GroupResult.Fail(T("Marks have been entered, so the exam must stay published."));
            }
        }

        exam.Title = form.Title.Trim();
        exam.SubjectId = form.SubjectId;
        exam.GradeLevel = form.GradeLevel;
        exam.TotalMarks = form.TotalMarks;
        exam.PassMarks = form.PassMarks;
        exam.ScheduledAtUtc = when;
        exam.DurationMinutes = form.DurationMinutes;
        exam.IsPublished = form.IsPublished;

        await db.SaveChangesAsync();
        return GroupResult.Ok(exam.Id, T("Exam updated."));
    }
}
