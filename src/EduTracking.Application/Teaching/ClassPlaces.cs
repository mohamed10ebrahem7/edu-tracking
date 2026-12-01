using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// The only way a place in a class is taken or given back, shared by the teacher's and the
/// student's side. Both are conditional UPDATEs, so two people can never claim the last place.
/// </summary>
internal static class ClassPlaces
{
    /// <summary>Zero rows affected means the class filled up first.</summary>
    public static async Task<bool> ClaimPlaceAsync(this IApplicationDbContext db, int groupId)
    {
        var now = DateTime.UtcNow;

        var affected = await db.ClassGroups
            .Where(g => g.Id == groupId && g.MembersCount < g.MaxStudents)
            .ExecuteUpdateAsync(set => set
                .SetProperty(g => g.MembersCount, g => g.MembersCount + 1)
                .SetProperty(g => g.UpdatedAtUtc, now));

        return affected == 1;
    }

    public static Task ReleasePlaceAsync(this IApplicationDbContext db, int groupId)
    {
        var now = DateTime.UtcNow;

        return db.ClassGroups
            .Where(g => g.Id == groupId && g.MembersCount > 0)
            .ExecuteUpdateAsync(set => set
                .SetProperty(g => g.MembersCount, g => g.MembersCount - 1)
                .SetProperty(g => g.UpdatedAtUtc, now));
    }
}
