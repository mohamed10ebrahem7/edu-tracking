using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetSubjectsPageQuery(string CurrentUserName, string? Search, string? Status) : IQuery<AdminSubjectsViewModel>;

internal sealed class GetSubjectsPageQueryHandler(IApplicationDbContext db) : IQueryHandler<GetSubjectsPageQuery, AdminSubjectsViewModel>
{
    public async Task<AdminSubjectsViewModel> Handle(GetSubjectsPageQuery request, CancellationToken cancellationToken)
    {
        var currentUserName = request.CurrentUserName;
        var search = request.Search;
        var status = request.Status;

        var all = await db.Subjects
            .OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name)
            .Select(s => new AdminSubjectRow(
                s.Id, s.Name, s.NameAr, s.Code, s.Description, s.IsActive,
                s.Teachers.Count, s.ClassGroups.Count, s.Exams.Count)
            {
                CanDelete = !s.Teachers.Any() && !s.ClassGroups.Any() && !s.Sessions.Any() && !s.Exams.Any()
            })
            .ToListAsync();

        IEnumerable<AdminSubjectRow> rows = all;
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            rows = rows.Where(s =>
                s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (s.NameAr is not null && SearchText.Normalize(s.NameAr).Contains(SearchText.Normalize(term))));
        }

        rows = status switch
        {
            AccountStatus.Active => rows.Where(s => s.IsActive),
            AccountStatus.Inactive => rows.Where(s => !s.IsActive),
            _ => rows
        };

        return new AdminSubjectsViewModel
        {
            CurrentUserName = currentUserName,
            Search = term,
            Status = status,
            Subjects = [.. rows],
            Stats =
            [
                new StatCard(N("Subjects"), all.Count.ToString(), null, "bi-book", "blue"),
                new StatCard(N("Active"), all.Count(s => s.IsActive).ToString(), null, "bi-check-circle", "green"),
                new StatCard(N("Inactive"), all.Count(s => !s.IsActive).ToString(), null, "bi-pause-circle", "gray"),
                new StatCard(N("Without an Arabic name"), all.Count(s => string.IsNullOrWhiteSpace(s.NameAr)).ToString(), null, "bi-translate", "orange")
            ]
        };
    }
}
