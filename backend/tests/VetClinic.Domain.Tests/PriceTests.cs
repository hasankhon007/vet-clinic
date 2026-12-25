using System.Globalization;
using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Tests;

// BR-10
public class PriceTests
{
    [Theory]
    [InlineData("0", true)]
    [InlineData("0.01", true)]
    [InlineData("25.5", true)]
    [InlineData("10.500", true)]
    [InlineData("9999999999.99", true)]
    [InlineData("10000000000", false)]
    [InlineData("0.001", false)]
    [InlineData("10.005", false)]
    [InlineData("-0.01", false)]
    public void Price_has_at_most_two_decimals_is_not_negative_and_fits_the_stored_form(string amount, bool expected) =>
        Assert.Equal(expected, Price.IsValid(decimal.Parse(amount, CultureInfo.InvariantCulture)));
}
