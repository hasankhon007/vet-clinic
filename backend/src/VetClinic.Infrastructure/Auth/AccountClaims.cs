namespace VetClinic.Infrastructure.Auth;

/// <summary>Claim names of the signed-in user.</summary>
public static class AccountClaims
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string EmployeeId = "employee_id";
    public const string OwnerId = "owner_id";
}
