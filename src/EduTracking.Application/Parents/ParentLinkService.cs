using System.Security.Cryptography;
using System.Text;
using EduTracking.Application.Accounts;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduTracking.Application.Parents;

/// <summary>
/// Lets a parent link to a child who already has an account, with the child's consent: the
/// student creates a short one-time code and gives it to the parent, who enters it with the
/// child's username. Without the code, a parent cannot attach themselves to any student.
/// </summary>
public class ParentLinkService(IApplicationDbContext db, IOptions<RegistrationOptions> options)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(48);

    /// <summary>The same message for every failure, so the form reveals nothing about which usernames exist.</summary>
    public const string NoMatch = "That username and code do not match, or the code has expired. Ask your child for a new code.";

    // Letters and digits that cannot be mistaken for one another when read out.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public bool Enabled => options.Value.Enabled;

    /// <summary>Creates a fresh code for the student, replacing any earlier one.</summary>
    public async Task<(string Code, DateTime ExpiresAtUtc)?> CreateCodeAsync(Guid studentId)
    {
        var student = await db.Students.FirstOrDefaultAsync(s => s.UserId == studentId && s.User.IsActive);
        if (student is null)
        {
            return null;
        }

        var code = new string(Enumerable.Range(0, 8).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
        student.ParentLinkCode = code;
        student.ParentLinkCodeExpiresAtUtc = DateTime.UtcNow.Add(CodeLifetime);
        await db.SaveChangesAsync();

        return (code, student.ParentLinkCodeExpiresAtUtc.Value);
    }

    public async Task CancelCodeAsync(Guid studentId)
    {
        var student = await db.Students.FirstOrDefaultAsync(s => s.UserId == studentId);
        if (student is not null)
        {
            student.ParentLinkCode = null;
            student.ParentLinkCodeExpiresAtUtc = null;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Links the parent to the child named by <paramref name="userName"/> if the code matches.</summary>
    public async Task<GroupResult> LinkAsync(Guid parentId, string? userName, string? code, string? relationship)
    {
        if (!Enabled)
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
        var typed = Normalise(code);
        if (string.IsNullOrEmpty(normalisedName) || typed.Length == 0)
        {
            return GroupResult.Fail(NoMatch);
        }

        var student = await db.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.User.NormalizedUserName == normalisedName && s.User.IsActive);

        var now = DateTime.UtcNow;
        if (student?.ParentLinkCode is not { } stored
            || student.ParentLinkCodeExpiresAtUtc is not { } expires || expires <= now
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(typed)))
        {
            return GroupResult.Fail(NoMatch);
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

    /// <summary>Accepts the code as typed: any case, with or without spaces and dashes.</summary>
    private static string Normalise(string? code) =>
        new string((code ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
}
