using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// Shared lookups for the student portal. Every student query is scoped to the signed-in
/// student's id, which is also their user id.
/// </summary>
public class StudentPortalService(IApplicationDbContext db, Microsoft.Extensions.Options.IOptions<Accounts.RegistrationOptions> registration)
{
    /// <summary>Null when the account has no student profile or has been deactivated.</summary>
    public Task<StudentProfileHeader?> GetHeaderAsync(Guid studentId) =>
        db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId && s.User.IsActive)
            .Select(s => new StudentProfileHeader(s.UserId, s.User.FullName, s.GradeLevel, s.User.TimeZoneId))
            .FirstOrDefaultAsync();

    public async Task<StudentAccountViewModel?> GetAccountAsync(Guid studentId)
    {
        var account = await db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId && s.User.IsActive)
            .Select(s => new
            {
                s.User.FullName,
                s.User.UserName,
                s.User.Email,
                s.User.PhoneNumber,
                s.GradeLevel,
                s.School,
                s.DateOfBirth,
                s.User.TimeZoneId,
                s.User.CreatedAtUtc,
                Guardians = s.Parents.OrderBy(p => p.Parent.User.FullName).Select(p => p.Parent.User.FullName).ToList(),
                s.ParentLinkCode,
                s.ParentLinkCodeExpiresAtUtc
            })
            .FirstOrDefaultAsync();

        if (account is null)
        {
            return null;
        }

        var clock = new Domain.Common.WallClock(account.TimeZoneId);
        var codeValid = account.ParentLinkCode is not null && account.ParentLinkCodeExpiresAtUtc > DateTime.UtcNow;

        var model = new StudentAccountViewModel
        {
            FullName = account.FullName,
            UserName = account.UserName ?? "",
            Email = account.Email,
            Phone = account.PhoneNumber,
            GradeLevel = account.GradeLevel,
            School = account.School,
            DateOfBirth = account.DateOfBirth,
            TimeZone = new Domain.Common.WallClock(account.TimeZoneId).ZoneName,
            MemberSinceUtc = account.CreatedAtUtc,
            Guardians = account.Guardians,
            ParentLinkingOpen = registration.Value.Enabled,
            ParentLinkCode = codeValid ? account.ParentLinkCode : null,
            ParentLinkCodeExpiresLocal = codeValid && clock.ToLocal(account.ParentLinkCodeExpiresAtUtc!.Value) is var (d, t)
                ? d.ToDateTime(t) : null
        };

        return new StudentProfileHeader(studentId, account.FullName, account.GradeLevel, account.TimeZoneId).Apply(model);
    }
}
