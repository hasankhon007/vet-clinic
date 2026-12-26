using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Owners;

/// <summary>Creates the login of an existing owner, with the password the administrator sets (A1).</summary>
public sealed class CreateOwnerLoginHandler(IOwnerStore owners, IUserAccounts accounts, IPasswordHashing passwords)
{
    public async Task<OwnerDetails> HandleAsync(
        Guid ownerId, string? email, string? password, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
        if (owner.UserId is not null)
        {
            throw new ConflictException("This owner already has a login.");
        }

        var errors = new Dictionary<string, string[]>();
        var normalized = User.NormalizeEmail(email ?? string.Empty);
        AccountInput.CheckEmail(normalized, errors);
        AccountInput.CheckPassword(password, errors);
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        if (await accounts.FindByEmailAsync(normalized, cancellationToken) is not null)
        {
            throw new ConflictException("This email is already used by another account.");
        }

        // No error means that the password is present.
        var user = new User(normalized, passwords.Hash(password!), Role.PetOwner);
        owner.LinkLogin(user);
        await owners.AddLoginAsync(user, cancellationToken);

        return new OwnerDetails(owner.Id, owner.FullName, owner.Phone, owner.Email, user.Email);
    }
}
