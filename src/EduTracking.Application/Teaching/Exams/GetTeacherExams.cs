using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetTeacherExamsQuery(Guid TeacherId, string CurrentUserName) : IQuery<TeacherExamsViewModel>;

internal sealed class GetTeacherExamsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTeacherExamsQuery, TeacherExamsViewModel>
{
    public async Task<TeacherExamsViewModel> Handle(GetTeacherExamsQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var currentUserName = request.CurrentUserName;

        var clock = await db.TeacherClockAsync(teacherId);
        var now = DateTime.UtcNow;

        var exams = await db.Exams
            .AsNoTracking()
            .Where(e => e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id,
                e.Title,
                Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name,
                e.GradeLevel,
                e.ScheduledAtUtc,
                e.DurationMinutes,
                e.TotalMarks,
                e.IsPublished,
                Expected = db.ClassGroupMembers
                    .Where(m => m.Status == MemberStatus.Active
                        && m.ClassGroup.TeacherId == teacherId
                        && m.ClassGroup.SubjectId == e.SubjectId
                        && m.ClassGroup.GradeLevel == e.GradeLevel)
                    .Select(m => m.StudentId)
                    .Distinct()
                    .Count(),
                Marked = e.Attempts.Count(a => a.Score != null),
                Released = e.ResultsReleasedAtUtc != null
            })
            .ToListAsync();

        var rows = exams.Select(e => new
        {
            e.ScheduledAtUtc,
            Row = new TeacherExamRow(e.Id, e.Title, e.Subject, e.GradeLevel,
                e.ScheduledAtUtc is { } at ? TeacherExamSupport.Local(clock, at) : null,
                e.DurationMinutes, e.TotalMarks, e.IsPublished, Math.Max(e.Expected, e.Marked), e.Marked, e.Released)
        }).ToList();

        return new TeacherExamsViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ZoneName = clock.ZoneName,
            Upcoming = [.. rows.Where(r => r.ScheduledAtUtc is null || r.ScheduledAtUtc > now).OrderBy(r => r.ScheduledAtUtc).Select(r => r.Row)],
            Past = [.. rows.Where(r => r.ScheduledAtUtc <= now).OrderByDescending(r => r.ScheduledAtUtc).Select(r => r.Row)]
        };
    }
}
