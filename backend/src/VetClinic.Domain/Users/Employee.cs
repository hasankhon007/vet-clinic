using System.Diagnostics.CodeAnalysis;

namespace VetClinic.Domain.Users;

/// <summary>A member of staff and the login account that belongs to them.</summary>
public sealed class Employee
{
    public const int MaxFullNameLength = 200;
    public const int MaxSpecializationLength = 200;

    /// <summary>The employee takes the role of the account, so the two cannot differ.</summary>
    public Employee(string fullName, User user, string? specialization = null)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!IsEmployeeRole(user.Role))
        {
            throw new ArgumentException("Only administrators and veterinarians are employees.", nameof(user));
        }

        Id = Guid.NewGuid();
        Role = user.Role;
        Update(fullName, specialization);
        UserId = user.Id;
        IsActive = true;
    }

    // Used by EF Core, which cannot pass the account to the public constructor.
    private Employee()
    {
        FullName = string.Empty;
    }

    public Guid Id { get; private set; }

    public string FullName { get; private set; }

    public Role Role { get; private set; }

    public string? Specialization { get; private set; }

    public Guid UserId { get; private set; }

    public bool IsActive { get; private set; }

    public static bool IsEmployeeRole(Role role) => role is Role.Administrator or Role.Veterinarian;

    public static bool MayHaveSpecialization(Role role) => role == Role.Veterinarian;

    /// <summary>Stops the employee from signing in and being assigned (BR-20). There is no way back (A2).</summary>
    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Changes what may be edited after creation. The role, the account and the active flag stay as they are.
    /// </summary>
    [MemberNotNull(nameof(FullName))]
    public void Update(string fullName, string? specialization)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        if (!string.IsNullOrWhiteSpace(specialization) && !MayHaveSpecialization(Role))
        {
            throw new ArgumentException("Only a veterinarian has a specialization.", nameof(specialization));
        }

        FullName = fullName.Trim();
        Specialization = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim();
    }
}
