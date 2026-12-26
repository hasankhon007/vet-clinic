using VetClinic.Application.Errors;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

public sealed class SignInHandler(IUserAccounts accounts, IPasswordHashing passwords, IAccessTokenIssuer tokens)
{
    // One message for every refusal, so that the response does not reveal which accounts exist.
    private const string Refusal = "The email or password is incorrect, or the account cannot be used.";

    public async Task<AccessToken> HandleAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(email))
        {
            errors["email"] = ["Email is required."];
        }

        if (string.IsNullOrEmpty(password))
        {
            errors["password"] = ["Password is required."];
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            throw new ValidationException(errors);
        }

        var account = await accounts.FindByEmailAsync(User.NormalizeEmail(email), cancellationToken);
        // Verified even for an unknown email, so that the response time does not reveal which accounts exist.
        var passwordMatches = passwords.Matches(account?.PasswordHash ?? passwords.DummyHash, password);
        if (account is null || !passwordMatches || !account.MayBeUsed)
        {
            throw new AuthenticationFailedException(Refusal);
        }

        return tokens.Issue(account.UserId);
    }
}
