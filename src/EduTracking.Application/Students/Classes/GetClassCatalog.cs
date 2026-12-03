using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using EduTracking.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

public sealed record GetClassCatalogQuery(Guid StudentId, ClassCatalogFilter Filter) : IQuery<ClassCatalogViewModel?>;

internal sealed class GetClassCatalogQueryHandler(StudentClassSupport shared, ISender sender) : IQueryHandler<GetClassCatalogQuery, ClassCatalogViewModel?>
{
    public async Task<ClassCatalogViewModel?> Handle(GetClassCatalogQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var filter = request.Filter;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        var query = shared.JoinableClasses(student.GradeLevel, today);

        if (filter.SubjectId is { } subjectId)
        {
            query = query.Where(g => g.SubjectId == subjectId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(g => (g.Title != null && g.Title.Contains(term))
                || g.Subject.Name.Contains(term) || (g.Subject.NameAr != null && g.Subject.NameAr.Contains(term))
                || g.Teacher.User.SearchName.Contains(SearchText.Normalize(term)));
        }

        var classes = await query
            .AsNoTracking()
            .OrderBy(g => IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name).ThenBy(g => g.StartDate)
            .Select(g => new
            {
                g.Id,
                g.Title,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                Teacher = g.Teacher.User.FullName,
                g.Kind,
                g.MembersCount,
                g.MaxStudents,
                g.EndDate,
                g.IsOpenForEnrollment,
                g.Teacher.IsAcceptingBookings,
                Meetings = g.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList(),
                IsMember = g.Members.Any(m => m.StudentId == studentId && m.Status == MemberStatus.Active),
                IsPending = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Pending)
            })
            .ToListAsync();

        var subjects = await shared.JoinableClasses(student.GradeLevel, today)
            .Select(g => new { g.Subject.Id, Name = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name })
            .Distinct()
            .OrderBy(s => s.Name)
            .ToListAsync();

        return student.Apply(new ClassCatalogViewModel
        {
            Filter = filter,
            GradeLevel = student.GradeLevel,
            ZoneName = clock.ZoneName,
            Subjects = [.. subjects.Select(s => new CatalogSubject(s.Id, s.Name))],
            Classes = [.. classes
                .Where(c => c.Meetings.Count > 0 || c.IsMember)
                .Select(c => new CatalogClassRow(
                    c.Id,
                    string.IsNullOrWhiteSpace(c.Title) ? c.Subject : c.Title,
                    c.Subject,
                    c.Teacher,
                    c.Kind,
                    StudentClassSupport.WeeklyPattern(clock, c.Meetings.Select(m => (m.StartUtc, m.EndUtc))),
                    c.Meetings.Count > 0 ? StudentClassSupport.Local(clock, c.Meetings[0].StartUtc) : null,
                    c.Meetings.Count,
                    c.MembersCount,
                    c.MaxStudents,
                    c.EndDate,
                    StudentClassSupport.StateOf(c.IsMember, c.IsPending, c.IsOpenForEnrollment && c.IsAcceptingBookings,
                        c.MembersCount >= c.MaxStudents)))]
        });
    }
}
