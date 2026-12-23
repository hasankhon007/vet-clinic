namespace VetClinic.Domain.Users;

/// <summary>A login account.</summary>
public sealed class User
{
    public const int MaxEmailLength = 254;

    public User(string email, string passwordHash, Role role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Id = Guid.NewGuid();
        Email = NormalizeEmail(email);
        PasswordHash = passwordHash;
        Role = role;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; }

    public string PasswordHash { get; private set; }

    public Role Role { get; private set; }

    /// <summary>The stored form of an email address, so that letter case does not create a second account.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
