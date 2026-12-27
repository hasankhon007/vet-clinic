using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Owners;

/// <summary>Creates the login of an existing owner, with the password the administrator sets (A1).</summary>
public sealed class CreateOwnerLoginHandler(
    IOwnerStore owners, IUserAccounts accounts, IPasswordHashing passwords, ITransactionRunner transactions)
{
    public async Task<OwnerDetails> HandleAsync(
        Guid ownerId, string? email, string? password, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => CreateAsync(ownerId, email, password, cancellationToken), cancellationToken);

        return await owners.FindDetailsAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
    }

    private async Task CreateAsync(
        Guid ownerId, string? email, string? password, CancellationToken cancellationToken)
    {
        var owner = await owners.LockAsync(ownerId, cancellationToken)
            ?? throw new NotFoundException("The owner does not exist.");
        if (owner.DeletedAt is not null)
        {
            throw new ConflictException("The owner is deleted and cannot get a login.");
        }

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
    }
}
