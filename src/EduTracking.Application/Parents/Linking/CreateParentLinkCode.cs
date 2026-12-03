using System.Security.Cryptography;
using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

/// <summary>Creates a fresh code for the student, replacing any earlier one.</summary>
public sealed record CreateParentLinkCodeCommand(Guid StudentId) : ICommand<(string Code, DateTime ExpiresAtUtc)?>;

internal sealed class CreateParentLinkCodeCommandHandler(IApplicationDbContext db) : ICommandHandler<CreateParentLinkCodeCommand, (string Code, DateTime ExpiresAtUtc)?>
{
    public async Task<(string Code, DateTime ExpiresAtUtc)?> Handle(CreateParentLinkCodeCommand request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;

        var student = await db.Students.FirstOrDefaultAsync(s => s.UserId == studentId && s.User.IsActive);
        if (student is null)
        {
            return null;
        }

        var code = new string(Enumerable.Range(0, 8).Select(_ => ParentLinkSupport.Alphabet[RandomNumberGenerator.GetInt32(ParentLinkSupport.Alphabet.Length)]).ToArray());
        student.ParentLinkCode = code;
        student.ParentLinkCodeExpiresAtUtc = DateTime.UtcNow.Add(ParentLinkSupport.CodeLifetime);
        await db.SaveChangesAsync();

        return (code, student.ParentLinkCodeExpiresAtUtc.Value);
    }
}
