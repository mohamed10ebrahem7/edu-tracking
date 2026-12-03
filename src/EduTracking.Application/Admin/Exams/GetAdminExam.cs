using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminExamQuery(Guid AdminId, int Id, string CurrentUserName) : IQuery<AdminExamDetailViewModel?>;

internal sealed class GetAdminExamQueryHandler(IApplicationDbContext db, AdminLookups classes, AdminExamSupport shared) : IQueryHandler<GetAdminExamQuery, AdminExamDetailViewModel?>
{
    public async Task<AdminExamDetailViewModel?> Handle(GetAdminExamQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var id = request.Id;
        var currentUserName = request.CurrentUserName;

        var clock = await classes.AdminClockAsync(adminId);
        var row = (await shared.Rows(db.Exams.Where(e => e.Id == id), clock)).FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        var exam = await db.Exams
            .Where(e => e.Id == id)
            .Select(e => new { e.TotalMarks, e.PassMarks, e.DurationMinutes, e.ResultsReleasedAtUtc })
            .SingleAsync();

        var results = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == id)
            .OrderBy(a => a.Student.User.FullName)
            .Select(a => new AdminExamResultRow(a.StudentId, a.Student.User.FullName, a.Score, a.Grade, a.TeacherFeedback,
                exam.TotalMarks, exam.PassMarks))
            .ToListAsync();

        return new AdminExamDetailViewModel
        {
            CurrentUserName = currentUserName,
            Exam = row,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            DurationMinutes = exam.DurationMinutes,
            ReleasedLocal = exam.ResultsReleasedAtUtc is { } at ? AdminExamSupport.Local(clock, at) : null,
            Results = results
        };
    }
}
