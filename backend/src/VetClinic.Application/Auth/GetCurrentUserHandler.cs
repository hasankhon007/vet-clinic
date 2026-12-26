using VetClinic.Application.Errors;

namespace VetClinic.Application.Auth;

public sealed class GetCurrentUserHandler(ICurrentUser currentUser, IUserAccounts accounts)
{
    public async Task<CurrentUserDetails> HandleAsync(CancellationToken cancellationToken)
    {
        var account = await accounts.FindByIdAsync(currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("The user does not exist.");

        return new CurrentUserDetails(account.UserId, account.Email, account.Role, account.EmployeeId);
    }
}
