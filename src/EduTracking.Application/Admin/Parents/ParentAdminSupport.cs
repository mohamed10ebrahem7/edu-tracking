using EduTracking.Domain;
using EduTracking.Domain.Identity;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// The Users &gt; Parents screens. A parent is an <see cref="ApplicationUser"/> in the Parent
/// role plus a <see cref="Parent"/> profile, linked to students through <see cref="ParentStudent"/>.
/// Every child keeps exactly one primary contact, which this service maintains whenever
/// links change.
/// </summary>
public sealed class ParentAdminSupport(IApplicationDbContext db)
{
    /// <summary>Students that can be attached as children.</summary>
    public async Task<IReadOnlyList<StudentOption>> GetStudentOptionsAsync()
    {
        var students = await db.Students
            .Where(s => s.User.IsActive)
            .OrderBy(s => s.User.FullName)
            .Select(s => new { s.UserId, s.User.FullName, s.GradeLevel })
            .ToListAsync();

        return [.. students.Select(s => new StudentOption(s.UserId, s.FullName, Ui.GradeLabel(s.GradeLevel)))];
    }

    // ---------- helpers ----------

    internal void SyncChildren(Parent parent, ParentFormViewModel form)
    {
        foreach (var link in parent.Children.Where(c => !form.StudentIds.Contains(c.StudentId)).ToList())
        {
            db.ParentStudents.Remove(link);
        }

        var kept = parent.Children.Where(c => form.StudentIds.Contains(c.StudentId)).ToList();
        foreach (var link in kept)
        {
            link.Relationship = form.Relationship;
            link.IsPrimaryContact = form.IsPrimaryContact;
        }

        var newStudentIds = form.StudentIds
            .Distinct()
            .Where(id => kept.All(c => c.StudentId != id));

        foreach (var studentId in newStudentIds)
        {
            db.ParentStudents.Add(new ParentStudent
            {
                ParentId = parent.UserId,
                StudentId = studentId,
                Relationship = form.Relationship,
                IsPrimaryContact = form.IsPrimaryContact
            });
        }
    }

    /// <summary>
    /// Leaves each affected child with exactly one primary contact. The parent being edited
    /// takes the role when <paramref name="isPrimary"/> is set; when they decline it, or drop
    /// the child, it passes to another guardian. A child's only guardian always holds it,
    /// because somebody has to be the contact of record.
    /// </summary>
    internal async Task SetPrimaryContactsAsync(IEnumerable<Guid> studentIds, Guid parentId, bool isPrimary)
    {
        var ids = studentIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var links = await db.ParentStudents
            .Where(ps => ids.Contains(ps.StudentId))
            .OrderBy(ps => ps.ParentId)
            .ToListAsync();

        foreach (var guardians in links.GroupBy(ps => ps.StudentId))
        {
            var mine = guardians.FirstOrDefault(ps => ps.ParentId == parentId);
            var others = guardians.Where(ps => ps.ParentId != parentId).ToList();

            var contact = isPrimary && mine is not null
                ? mine
                : others.FirstOrDefault(ps => ps.IsPrimaryContact) ?? others.FirstOrDefault() ?? mine;

            foreach (var link in guardians)
            {
                link.IsPrimaryContact = link == contact;
            }
        }

        await db.SaveChangesAsync();
    }

    internal static IQueryable<Parent> ApplyFilters(IQueryable<Parent> query, ParentFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(p =>
                p.User.SearchName.Contains(SearchText.Normalize(search)) ||
                p.User.Email!.Contains(search) ||
                p.User.UserName!.Contains(search) ||
                p.Children.Any(c => c.Student.User.SearchName.Contains(SearchText.Normalize(search))));
        }

        if (filter.WithoutChildren == true)
        {
            query = query.Where(p => !p.Children.Any());
        }

        return filter.Status switch
        {
            AccountStatus.Active => query.Where(p => p.User.IsActive && !p.User.MustChangePassword),
            AccountStatus.Pending => query.Where(p => p.User.IsActive && p.User.MustChangePassword),
            AccountStatus.Inactive => query.Where(p => !p.User.IsActive && !p.User.AwaitingApproval),
            AccountStatus.AwaitingApproval => query.Where(p => p.User.AwaitingApproval),
            _ => query
        };
    }

    internal async Task<IReadOnlyList<StatCard>> GetStatsAsync()
    {
        var total = await db.Parents.CountAsync();
        var active = await db.Parents.CountAsync(p => p.User.IsActive);
        var pending = await db.Parents.CountAsync(p => p.User.IsActive && p.User.MustChangePassword);
        var withoutChildren = await db.Parents.CountAsync(p => !p.Children.Any());

        return
        [
            new StatCard(N("Total Parents"), total.ToString(), null, "bi-people", "purple"),
            new StatCard(N("Active"), active.ToString(), null, "bi-check2-circle", "green"),
            new StatCard(N("Awaiting First Sign-in"), pending.ToString(), null, "bi-hourglass-split", "orange"),
            new StatCard(N("No Child Linked"), withoutChildren.ToString(), null, "bi-person-dash", "red")
        ];
    }
}
