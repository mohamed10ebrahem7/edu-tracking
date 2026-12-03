using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

/// <summary>
/// The parent portal's entry point. A parent sees only the active children an admin linked
/// to them; every child page resolves its child through <see cref="ParentHeader.Resolve"/>.
/// </summary>
public sealed class ParentPortalSupport(IApplicationDbContext db)
{
    /// <summary>Null when the account has no parent profile or has been deactivated.</summary>
    public async Task<ParentHeader?> GetHeaderAsync(Guid parentId)
    {
        var parent = await db.Parents
            .AsNoTracking()
            .Where(p => p.UserId == parentId && p.User.IsActive)
            .Select(p => new
            {
                p.User.FullName,
                p.User.TimeZoneId,
                Children = p.Children
                    .Where(c => c.Student.User.IsActive)
                    .OrderBy(c => c.Student.User.FullName)
                    .Select(c => new ChildSummary(c.StudentId, c.Student.User.FullName, c.Student.GradeLevel, c.Relationship,
                        c.Student.User.TimeZoneId))
                    .ToList()
            })
            .FirstOrDefaultAsync();

        return parent is null ? null : new ParentHeader(parentId, parent.FullName, parent.TimeZoneId, parent.Children);
    }
}
