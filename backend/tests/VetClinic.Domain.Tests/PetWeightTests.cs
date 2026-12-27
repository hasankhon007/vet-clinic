using System.Globalization;
using VetClinic.Domain.Appointments;

namespace VetClinic.Domain.Tests;

public class PetWeightTests
{
    [Theory]
    [InlineData("0.001", true)]
    [InlineData("4.2500", true)]
    [InlineData("99999.999", true)]
    [InlineData("0", false)]
    [InlineData("-0.001", false)]
    [InlineData("0.0001", false)]
    [InlineData("100000", false)]
    public void Weight_is_above_zero_with_three_decimal_places_at_most(string kilograms, bool expected) =>
        Assert.Equal(expected, PetWeight.IsValid(decimal.Parse(kilograms, CultureInfo.InvariantCulture)));
}
