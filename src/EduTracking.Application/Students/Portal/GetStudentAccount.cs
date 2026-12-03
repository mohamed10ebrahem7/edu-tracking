using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

public sealed record GetStudentAccountQuery(Guid StudentId) : IQuery<StudentAccountViewModel?>;

internal sealed class GetStudentAccountQueryHandler(IApplicationDbContext db, Microsoft.Extensions.Options.IOptions<Accounts.RegistrationOptions> registration) : IQueryHandler<GetStudentAccountQuery, StudentAccountViewModel?>
{
    public async Task<StudentAccountViewModel?> Handle(GetStudentAccountQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;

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
