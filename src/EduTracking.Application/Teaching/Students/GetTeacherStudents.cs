using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetTeacherStudentsQuery(Guid TeacherId, string CurrentUserName, string? Search) : IQuery<TeacherStudentsViewModel>;

internal sealed class GetTeacherStudentsQueryHandler(IApplicationDbContext db, TeacherStudentsSupport shared) : IQueryHandler<GetTeacherStudentsQuery, TeacherStudentsViewModel>
{
    public async Task<TeacherStudentsViewModel> Handle(GetTeacherStudentsQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var currentUserName = request.CurrentUserName;
        var search = request.Search;

        var members = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId)
            .Select(m => new
            {
                m.StudentId,
                m.Student.User.FullName,
                m.Student.GradeLevel,
                m.Status,
                ClassName = m.ClassGroup.Title ?? (IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name)
            })
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var folded = SearchText.Normalize(term);
            members = [.. members.Where(m => SearchText.Normalize(m.FullName).Contains(folded, StringComparison.Ordinal))];
        }

        var ids = members.Select(m => m.StudentId).Distinct().ToList();
        var attendance = await shared.AttendanceAsync(teacherId, ids);
        var exams = await shared.ExamMarksAsync(teacherId, ids);

        var rows = members
            .GroupBy(m => m.StudentId)
            .Select(g =>
            {
                var first = g.First();
                var marks = exams.Where(e => e.StudentId == g.Key && e.Score is not null && e.TotalMarks > 0).ToList();
                return new TeacherStudentRow(
                    g.Key,
                    first.FullName,
                    first.GradeLevel,
                    [.. g.Where(m => m.Status == MemberStatus.Active).Select(m => m.ClassName).Distinct().Order()],
                    TeacherStudentsSupport.Summarise(first.FullName, attendance.Where(a => a.StudentId == g.Key)),
                    marks.Count == 0 ? null : Math.Round(marks.Average(m => m.Score!.Value / m.TotalMarks * 100), 1),
                    marks.Count);
            })
            .OrderByDescending(r => r.IsCurrent)
            .ThenBy(r => r.Name)
            .ToList();

        return new TeacherStudentsViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            Search = search,
            Students = rows
        };
    }
}
