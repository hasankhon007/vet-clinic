using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Domain.Owners;

namespace VetClinic.Application.Owners;

/// <summary>Checks of the fields that both creating and updating an owner accept.</summary>
internal static class OwnerInput
{
    /// <returns>The phone number in its stored form.</returns>
    /// <exception cref="ValidationException">A field is missing or invalid.</exception>
    public static string Check(OwnerFields input)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(input.FullName))
        {
            errors["fullName"] = ["Full name is required."];
        }
        else if (input.FullName.Trim().Length > Owner.MaxFullNameLength)
        {
            errors["fullName"] = [$"Full name can have at most {Owner.MaxFullNameLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(input.Phone))
        {
            errors["phone"] = ["Phone is required."];
        }

        if (!PhoneNumber.TryNormalize(input.Phone, out var phone) && !errors.ContainsKey("phone"))
        {
            errors["phone"] = ["Enter the phone number with a leading + and the country code, 8 to 15 digits."];
        }

        if (!string.IsNullOrWhiteSpace(input.Email) && !AccountInput.IsEmailAddress(input.Email.Trim()))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // No error means that the phone number was accepted.
        return phone!;
    }
}
