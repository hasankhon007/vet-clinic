using System.Globalization;
using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

/// <summary>Checks of the fields that both creating and updating a pet accept.</summary>
internal static class PetInput
{
    /// <summary>Adds a message for every invalid field.</summary>
    /// <param name="today">The current date in the clinic time zone.</param>
    /// <returns>The fields to store, or null when there is any error.</returns>
    public static CheckedPet? Check(PetFields input, DateOnly today, Dictionary<string, string[]> errors)
    {
        CheckText(input.Name, "name", "Name", Pet.MaxNameLength, errors);
        CheckText(input.Breed, "breed", "Breed", Pet.MaxBreedLength, errors);
        CheckText(input.Coloring, "coloring", "Coloring", Pet.MaxColoringLength, errors);
        var species = Parse<Species>(input.Species, "species", "Species must be Dog, Cat or Other.", errors);
        var sex = Parse<Sex>(input.Sex, "sex", "Sex must be Male, Female or Unknown.", errors);

        if (!DateOnly.TryParseExact(
                input.DateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var born))
        {
            errors["dateOfBirth"] = ["Enter the date of birth."];
        }
        else if (!Pet.MayBeBornOn(born, today))
        {
            errors["dateOfBirth"] = ["The date of birth cannot be in the future."];
        }

        var chipNumber = ChipNumber.Normalize(input.ChipNumber);
        if (chipNumber?.Length > ChipNumber.MaxLength)
        {
            errors["chipNumber"] = [$"Chip number can have at most {ChipNumber.MaxLength} characters."];
        }

        // No error means that the texts are present.
        return errors.Count > 0
            ? null
            : new CheckedPet(input.Name!, species, input.Breed!, sex, born, input.Coloring!, chipNumber);
    }

    private static void CheckText(
        string? value, string field, string label, int maximum, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{label} is required."];
        }
        else if (value.Trim().Length > maximum)
        {
            errors[field] = [$"{label} can have at most {maximum} characters."];
        }
    }

    // Only the names are accepted: Enum.TryParse would also take numbers and lists of names.
    private static TEnum Parse<TEnum>(
        string? value, string field, string message, Dictionary<string, string[]> errors)
        where TEnum : struct, Enum
    {
        foreach (var option in Enum.GetValues<TEnum>())
        {
            if (option.ToString() == value)
            {
                return option;
            }
        }

        errors[field] = [message];
        return default;
    }
}
