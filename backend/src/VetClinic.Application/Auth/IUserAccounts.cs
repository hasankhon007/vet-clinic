namespace VetClinic.Application.Auth;

/// <summary>Reads login accounts. Implemented in Infrastructure.</summary>
public interface IUserAccounts
{
    /// <param name="email">The address in its stored form.</param>
    Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);
}
