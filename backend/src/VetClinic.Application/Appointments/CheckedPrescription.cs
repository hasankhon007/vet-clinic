using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary><see cref="PrescriptionFields"/> that are all valid.</summary>
internal sealed record CheckedPrescription(string Dosage, string Frequency, int DurationDays)
{
    /// <param name="errors">Errors that the caller has found, to answer together with those of the fields.</param>
    public static CheckedPrescription From(PrescriptionFields input, Dictionary<string, string[]>? errors = null)
    {
        errors ??= [];
        CheckText(input.Dosage, "dosage", "Dosage", Prescription.MaxDosageLength, errors);
        CheckText(input.Frequency, "frequency", "Frequency", Prescription.MaxFrequencyLength, errors);
        if (input.DurationDays is not > 0)
        {
            errors["durationDays"] = ["Enter the course duration as a whole number of days above zero."];
        }

        return errors.Count == 0
            ? new CheckedPrescription(input.Dosage!, input.Frequency!, input.DurationDays!.Value)
            : throw new ValidationException(errors);
    }

    private static void CheckText(
        string? value, string field, string label, int maxLength, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{label} is required."];
        }
        else if (value.Trim().Length > maxLength)
        {
            errors[field] = [$"{label} can have at most {maxLength} characters."];
        }
    }
}
