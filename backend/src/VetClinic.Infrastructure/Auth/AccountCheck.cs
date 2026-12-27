using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Application.Auth;

namespace VetClinic.Infrastructure.Auth;

/// <summary>
/// Runs after a token has been validated. A token stays valid until it expires, so every request asks the database
/// whether the account may still be used (BR-20), and takes the role from there.
/// </summary>
internal static class AccountCheck
{
    public static async Task RunAsync(TokenValidatedContext context)
    {
        var identity = context.Principal?.Identity as ClaimsIdentity;
        if (identity is null || !Guid.TryParse(identity.FindFirst(AccountClaims.UserId)?.Value, out var userId))
        {
            context.Fail("The token does not name a user.");
            return;
        }

        var accounts = context.HttpContext.RequestServices.GetRequiredService<IUserAccounts>();
        var account = await accounts.FindByIdAsync(userId, context.HttpContext.RequestAborted);
        if (account is null || !account.MayBeUsed)
        {
            context.Fail("The account can no longer be used.");
            return;
        }

        identity.AddClaim(new Claim(AccountClaims.Role, account.Role.ToString()));
        if (account.EmployeeId is { } employeeId)
        {
            identity.AddClaim(new Claim(AccountClaims.EmployeeId, employeeId.ToString()));
        }

        if (account.OwnerId is { } ownerId)
        {
            identity.AddClaim(new Claim(AccountClaims.OwnerId, ownerId.ToString()));
        }
    }
}
