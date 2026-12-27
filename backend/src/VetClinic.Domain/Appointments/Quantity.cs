namespace VetClinic.Domain.Appointments;

/// <summary>The rules of a line item quantity: above zero, with two decimal places at most (BR-10).</summary>
public static class Quantity
{
    public const int DecimalPlaces = 2;

    /// <summary>The largest quantity that fits the stored form, twelve digits with two after the point.</summary>
    public const decimal MaxValue = 9_999_999_999.99m;

    /// <summary>Zeros at the end do not count: 1.500 is the same quantity as 1.50.</summary>
    public static bool IsValid(decimal quantity) =>
        quantity is > 0 and <= MaxValue && decimal.Round(quantity, DecimalPlaces) == quantity;
}
