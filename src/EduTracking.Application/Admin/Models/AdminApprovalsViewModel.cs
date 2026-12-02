using EduTracking.Domain;

namespace EduTracking.Application.Admin;

/// <summary>Users &gt; Approvals: self-registered accounts waiting for an admin.</summary>
public class AdminApprovalsViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public bool SignUpEnabled { get; init; }
    public bool ApprovalRequired { get; init; }
    public IReadOnlyList<ApprovalRow> Waiting { get; init; } = [];
}

public record ApprovalRow(
    Guid Id,
    string Name,
    string UserName,
    string Role,
    string? Email,
    string? Phone,
    DateTime SignedUpUtc,
    GradeLevel? Grade,
    string? School,
    IReadOnlyList<string> Parents);
