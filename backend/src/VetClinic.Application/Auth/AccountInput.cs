using System.Net.Mail;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

/// <summary>Checks of the fields of a new login account, for employees and owners.</summary>
internal static class AccountInput
{
    private const int MinimumPasswordLength = 8;

    /// <param name="email">The address in its stored form.</param>
    public static void CheckEmail(string email, Dictionary<string, string[]> errors)
    {
        if (email.Length == 0)
        {
            errors["email"] = ["Email is required."];
        }
        else if (!IsEmailAddress(email))
        {
            errors["email"] = ["Enter a valid email address."];
        }
    }

    // MailAddress also accepts forms such as "Name <a@b>", so the whole text must be the address.
    public static bool IsEmailAddress(string email) =>
        email.Length <= User.MaxEmailLength
        && MailAddress.TryCreate(email, out var parsed)
        && parsed.Address == email;

    public static void CheckPassword(string? password, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumPasswordLength)
        {
            errors["password"] = [$"Password must have at least {MinimumPasswordLength} characters."];
        }
    }
}
