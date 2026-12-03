using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminExamsQuery(Guid AdminId, ExamFilter Filter, string CurrentUserName) : IQuery<AdminExamsViewModel>;

internal sealed class GetAdminExamsQueryHandler(IApplicationDbContext db, AdminLookups classes, AdminExamSupport shared) : IQueryHandler<GetAdminExamsQuery, AdminExamsViewModel>
{
    public async Task<AdminExamsViewModel> Handle(GetAdminExamsQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var filter = request.Filter;
        var currentUserName = request.CurrentUserName;

        var clock = await classes.AdminClockAsync(adminId);
        var now = DateTime.UtcNow;
        var query = db.Exams.AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.Subject.Name.Contains(term) || (e.Subject.NameAr != null && e.Subject.NameAr.Contains(term)) || e.CreatedByTeacher.User.SearchName.Contains(SearchText.Normalize(term)));
        }

        if (filter.TeacherId is { } teacher) query = query.Where(e => e.CreatedByTeacherId == teacher);
        if (filter.SubjectId is { } subject) query = query.Where(e => e.SubjectId == subject);

        query = filter.Status switch
        {
            ExamFilter.Upcoming => query.Where(e => e.IsPublished && e.ScheduledAtUtc > now),
            ExamFilter.Draft => query.Where(e => !e.IsPublished),
            ExamFilter.AwaitingRelease => query.Where(e => e.ResultsReleasedAtUtc == null && e.Attempts.Any(a => a.Score != null)),
            ExamFilter.Released => query.Where(e => e.ResultsReleasedAtUtc != null),
            _ => query
        };

        var total = await query.CountAsync();
        var page = Math.Max(1, filter.Page);
        var rows = await shared.Rows(query.OrderByDescending(e => e.ScheduledAtUtc).Skip((page - 1) * filter.PageSize).Take(filter.PageSize), clock);

        var released = await db.Exams.CountAsync(e => e.ResultsReleasedAtUtc != null);
        var awaiting = await db.Exams.CountAsync(e => e.ResultsReleasedAtUtc == null && e.Attempts.Any(a => a.Score != null));
        var upcoming = await db.Exams.CountAsync(e => e.IsPublished && e.ScheduledAtUtc > now);
        var releasedScores = await db.ExamAttempts
            .Where(a => a.Score != null && a.Exam.ResultsReleasedAtUtc != null)
            .Select(a => new { Score = a.Score!.Value, a.Exam.TotalMarks, a.Exam.PassMarks })
            .ToListAsync();
        var passRate = releasedScores.Count == 0 ? (decimal?)null
            : Math.Round(releasedScores.Count(s => s.Score >= s.PassMarks) * 100m / releasedScores.Count, 0);

        return new AdminExamsViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Exams = rows,
            Filter = filter,
            Page = new PageInfo { Current = page, Size = filter.PageSize, TotalItems = total },
            Subjects = await db.Subjects.OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name).Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name)).ToListAsync(),
            Teachers = await db.Teachers.OrderBy(t => t.User.FullName).Select(t => new PersonOption(t.UserId, t.User.FullName)).ToListAsync(),
            Stats =
            [
                new(N("Upcoming exams"), upcoming.ToString(), null, "bi-calendar-event", "purple"),
                new(N("Results released"), released.ToString(), null, "bi-award", "blue"),
                new(N("Marks not released"), awaiting.ToString(), awaiting == 0 ? null : T("Teachers to release"), "bi-eye-slash", awaiting == 0 ? "green" : "orange"),
                new(N("Pass rate"), passRate is { } rate ? $"{rate}%" : "—", N("Released results"), "bi-check2-circle", "green")
            ]
        };
    }
}
