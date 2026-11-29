using System.Net.Mail;
using EduTracking.Domain.Common;

namespace EduTracking.Domain.Students;

/// <summary>Value object: a validated, normalised (lower-case) e-mail address.</summary>
public sealed record Email
{
    public const int MaxLength = 254;

    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Create(string? value)
    {
        var trimmed = Guard.NotBlank(value, "Email", MaxLength);

        if (!MailAddress.TryCreate(trimmed, out var address) || address.Address != trimmed)
            throw new DomainException($"'{trimmed}' is not a valid email address.");

        return new Email(trimmed.ToLowerInvariant());
    }

    public override string ToString() => Value;
}
