using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Null when the student has never been in one of this teacher's classes.</summary>
public sealed record GetTeacherStudentQuery(Guid TeacherId, Guid StudentId, string CurrentUserName) : IQuery<TeacherStudentDetailViewModel?>;

internal sealed class GetTeacherStudentQueryHandler(IApplicationDbContext db, TeacherStudentsSupport shared) : IQueryHandler<GetTeacherStudentQuery, TeacherStudentDetailViewModel?>
{
    public async Task<TeacherStudentDetailViewModel?> Handle(GetTeacherStudentQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var studentId = request.StudentId;
        var currentUserName = request.CurrentUserName;

        var classes = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.StudentId == studentId)
            .Select(m => new
            {
                m.ClassGroupId,
                Name = m.ClassGroup.Title ?? (IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name),
                Subject = IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name,
                m.Status,
                m.JoinedAtUtc
            })
            .ToListAsync();

        if (classes.Count == 0)
        {
            return null;
        }

        var student = await db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId)
            .Select(s => new
            {
                s.User.FullName,
                s.GradeLevel,
                s.School,
                Guardians = s.Parents.OrderBy(p => p.Parent.User.FullName).Select(p => p.Parent.User.FullName).ToList()
            })
            .SingleAsync();

        var clock = await db.TeacherClockAsync(teacherId);
        var attendance = await shared.AttendanceAsync(teacherId, [studentId]);
        var exams = await shared.ExamMarksAsync(teacherId, [studentId]);
        var overall = TeacherStudentsSupport.Summarise(student.FullName, attendance);
        var marked = exams.Where(e => e.Score is not null && e.TotalMarks > 0).ToList();
        var average = marked.Count == 0 ? (decimal?)null : Math.Round(marked.Average(m => m.Score!.Value / m.TotalMarks * 100), 1);

        return new TeacherStudentDetailViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ZoneName = clock.ZoneName,
            StudentId = studentId,
            Name = student.FullName,
            Grade = student.GradeLevel,
            School = student.School,
            Guardians = student.Guardians,
            Classes = [.. classes
                .OrderBy(c => c.Status != MemberStatus.Active).ThenBy(c => c.Name)
                .Select(c => new StudentClassLine(c.ClassGroupId, c.Name, c.Subject, c.Status, c.JoinedAtUtc,
                    TeacherStudentsSupport.Summarise(c.Name, attendance.Where(a => a.GroupId == c.ClassGroupId))))],
            RecentMeetings = [.. attendance
                .OrderByDescending(a => a.StartUtc)
                .Take(TeacherStudentsSupport.RecentMeetingCount)
                .Select(a =>
                {
                    var (date, start) = clock.ToLocal(a.StartUtc);
                    return new StudentMeetingLine(a.SessionId, a.ClassName, date, start, a.Attendance, a.Rating, a.Comment);
                })],
            Exams = [.. exams
                .OrderByDescending(e => e.ScheduledAtUtc)
                .Select(e => new StudentExamLine(e.ExamId, e.Title, e.ScheduledAtUtc is { } at ? TeacherStudentsSupport.Local(clock, at) : null,
                    e.Score, e.TotalMarks, e.PassMarks, e.Grade, e.Released))],
            Stats =
            [
                new(N("Attendance"), overall.Rate is { } rate ? $"{rate}%" : "—",
                    overall.Marked == 0 ? T("No meetings marked yet") : T("{0} meetings marked", overall.Marked), "bi-calendar-check", "green"),
                new(N("Average rating"), overall.AverageRating is { } r ? $"{r:0.0} / 5" : "—", null, "bi-star", "orange"),
                new(N("Exam average"), average is { } a ? $"{a:0.0}%" : "—",
                    marked.Count == 0 ? T("No marks yet") : (marked.Count == 1 ? T("1 exam") : T("{0} exams", marked.Count)), "bi-award", "purple")
            ]
        };
    }
}
