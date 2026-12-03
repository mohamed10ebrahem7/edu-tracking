using System.Security.Cryptography;
using System.Text;
using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

/// <summary>Links the parent to the child named by <paramref name="userName"/> if the code matches.</summary>
public sealed record LinkChildCommand(Guid ParentId, string? UserName, string? Code, string? Relationship) : ICommand<GroupResult>;

internal sealed class LinkChildCommandHandler(IApplicationDbContext db, ParentLinkSupport shared) : ICommandHandler<LinkChildCommand, GroupResult>
{
    public async Task<GroupResult> Handle(LinkChildCommand request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;
        var userName = request.UserName;
        var code = request.Code;
        var relationship = request.Relationship;

        if (!shared.Enabled)
        {
            return GroupResult.Fail(T("Linking is done by the school. Ask an administrator to link your child."));
        }

        if (relationship is null || !Admin.ParentRelationship.All.Contains(relationship))
        {
            return GroupResult.Fail(T("Pick how you are related to the child."));
        }

        if (!await db.Parents.AnyAsync(p => p.UserId == parentId && p.User.IsActive))
        {
            return GroupResult.Fail(T("Your parent profile could not be found."));
        }

        var normalisedName = userName?.Trim().ToUpperInvariant();
        var typed = ParentLinkSupport.Normalise(code);
        if (string.IsNullOrEmpty(normalisedName) || typed.Length == 0)
        {
            return GroupResult.Fail(ParentLinkSupport.NoMatch);
        }

        var student = await db.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.User.NormalizedUserName == normalisedName && s.User.IsActive);

        var now = DateTime.UtcNow;
        if (student?.ParentLinkCode is not { } stored
            || student.ParentLinkCodeExpiresAtUtc is not { } expires || expires <= now
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(typed)))
        {
            return GroupResult.Fail(ParentLinkSupport.NoMatch);
        }

        if (await db.ParentStudents.AnyAsync(l => l.ParentId == parentId && l.StudentId == student.UserId))
        {
            return GroupResult.Fail(T("{0} is already linked to you.", student.User.FullName));
        }

        var hasPrimary = await db.ParentStudents.AnyAsync(l => l.StudentId == student.UserId && l.IsPrimaryContact);
        db.ParentStudents.Add(new ParentStudent
        {
            ParentId = parentId,
            StudentId = student.UserId,
            Relationship = relationship,
            IsPrimaryContact = !hasPrimary
        });

        // One use only.
        student.ParentLinkCode = null;
        student.ParentLinkCodeExpiresAtUtc = null;
        await db.SaveChangesAsync();

        return GroupResult.Ok(0, T("{0} is now linked to you.", student.User.FullName));
    }
}
