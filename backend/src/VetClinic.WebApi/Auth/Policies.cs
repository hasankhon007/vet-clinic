namespace VetClinic.WebApi.Auth;

/// <summary>Role policies. Every endpoint except health and sign-in declares one of them.</summary>
public static class Policies
{
    public const string Administrator = "Administrator";
    public const string Veterinarian = "Veterinarian";

    /// <summary>Administrators and veterinarians.</summary>
    public const string Staff = "Staff";

    public const string AnyRole = "AnyRole";
}
