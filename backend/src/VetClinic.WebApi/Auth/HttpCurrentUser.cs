using System.Security.Claims;
using VetClinic.Application.Auth;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Auth;

namespace VetClinic.WebApi.Auth;

/// <summary>Reads the current user from the claims of an authenticated request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid UserId => Guid.Parse(Required(AccountClaims.UserId));

    public Role Role => Enum.Parse<Role>(Required(AccountClaims.Role));

    public Guid? EmployeeId =>
        Guid.TryParse(User?.FindFirstValue(AccountClaims.EmployeeId), out var employeeId) ? employeeId : null;

    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    private string Required(string claim) =>
        User?.FindFirstValue(claim) ?? throw new InvalidOperationException("The request has no signed-in user.");
}
