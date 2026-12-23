using VetClinic.Domain.Pets;

namespace VetClinic.Domain.Tests;

public class ChipNumberTests
{
    [Theory]
    [InlineData("981000000000001", "981000000000001")]
    [InlineData(" 981 000-000 000001 ", "981000000000001")]
    [InlineData("ab-12cd", "AB12CD")]
    public void Spaces_and_dashes_are_stripped_and_letters_raised(string input, string expected) =>
        Assert.Equal(expected, ChipNumber.Normalize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" - ")]
    public void Blank_input_means_no_chip_number(string? input) => Assert.Null(ChipNumber.Normalize(input));
}
