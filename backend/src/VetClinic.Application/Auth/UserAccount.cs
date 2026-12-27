using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

/// <summary>A user together with what decides whether the account may be used.</summary>
public sealed record UserAccount(
    Guid UserId,
    string Email,
    string PasswordHash,
    Role Role,
    Guid? EmployeeId,
    bool IsEmployeeActive,
    Guid? OwnerId,
    bool IsOwnerDeleted)
{
    /// <summary>
    /// BR-20: staff need an active employee record. A pet owner may not be deleted (A14). Checked at sign-in and on
    /// every authenticated request.
    /// </summary>
    public bool MayBeUsed => Role == Role.PetOwner
        ? !IsOwnerDeleted
        : EmployeeId is not null && IsEmployeeActive;
}
