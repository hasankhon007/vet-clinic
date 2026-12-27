namespace VetClinic.Domain.Appointments;

/// <summary>The rules of a recorded weight in kilograms: above zero, with three decimal places at most.</summary>
public static class PetWeight
{
    public const int DecimalPlaces = 3;

    /// <summary>The largest weight that fits the stored form, eight digits with three after the point.</summary>
    public const decimal MaxValue = 99_999.999m;

    /// <summary>Zeros at the end do not count: 4.2500 is the same weight as 4.25.</summary>
    public static bool IsValid(decimal kilograms) =>
        kilograms is > 0 and <= MaxValue && decimal.Round(kilograms, DecimalPlaces) == kilograms;
}
