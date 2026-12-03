using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

public sealed record GetBookableSubjectsQuery : IQuery<IReadOnlyList<SubjectOption>>;

internal sealed class GetBookableSubjectsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetBookableSubjectsQuery, IReadOnlyList<SubjectOption>>
{
    public async Task<IReadOnlyList<SubjectOption>> Handle(GetBookableSubjectsQuery request, CancellationToken cancellationToken)
    {
        return await db.Subjects.Where(s => s.IsActive).OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name).Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name)).ToListAsync();
    }
}
