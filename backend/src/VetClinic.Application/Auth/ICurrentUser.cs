using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

/// <summary>The signed-in user of the current request.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }

    Role Role { get; }

    /// <summary>Set for administrators and veterinarians.</summary>
    Guid? EmployeeId { get; }

    /// <summary>The owner record linked to a pet owner account.</summary>
    Guid? OwnerId { get; }
}
