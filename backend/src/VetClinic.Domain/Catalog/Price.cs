namespace VetClinic.Domain.Catalog;

/// <summary>The rules of a price in the price list: two decimal places at most and not negative (BR-10).</summary>
public static class Price
{
    public const int DecimalPlaces = 2;

    /// <summary>The largest amount that fits the stored form, twelve digits with two after the point.</summary>
    public const decimal MaxValue = 9_999_999_999.99m;

    /// <summary>Zeros at the end do not count: 10.500 is the same price as 10.50.</summary>
    public static bool IsValid(decimal amount) =>
        amount is >= 0 and <= MaxValue && decimal.Round(amount, DecimalPlaces) == amount;
}
