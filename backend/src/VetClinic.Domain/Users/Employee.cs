namespace VetClinic.Domain.Users;

/// <summary>A member of staff and the login account that belongs to them.</summary>
public sealed class Employee
{
    /// <summary>The employee takes the role of the account, so the two cannot differ.</summary>
    public Employee(string fullName, User user, string? specialization = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentNullException.ThrowIfNull(user);

        if (user.Role is not (Role.Administrator or Role.Veterinarian))
        {
            throw new ArgumentException("Only administrators and veterinarians are employees.", nameof(user));
        }

        if (!string.IsNullOrWhiteSpace(specialization) && user.Role != Role.Veterinarian)
        {
            throw new ArgumentException("Only a veterinarian has a specialization.", nameof(specialization));
        }

        Id = Guid.NewGuid();
        FullName = fullName.Trim();
        Role = user.Role;
        Specialization = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim();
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
}
