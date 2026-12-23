using VetClinic.Domain.Owners;

namespace VetClinic.Domain.Tests;

// BR-13, A7
public class PhoneNumberTests
{
    [Theory]
    [InlineData("+998901234567", "+998901234567")]
    [InlineData(" +998 (90) 123-45-67 ", "+998901234567")]
    [InlineData("+998 [90] 123 45 67", "+998901234567")]
    [InlineData("+12345678", "+12345678")]
    [InlineData("+123456789012345", "+123456789012345")]
    public void Separators_are_stripped_and_8_to_15_digits_are_accepted(string input, string expected)
    {
        Assert.True(PhoneNumber.TryNormalize(input, out var phone));
        Assert.Equal(expected, phone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("998901234567")]
    [InlineData("00998901234567")]
    [InlineData("+1234567")]
    [InlineData("+1234567890123456")]
    [InlineData("+99890123456a")]
    [InlineData("+998.90.123.45.67")]
    [InlineData("++998901234567")]
    [InlineData("998+901234567")]
    [InlineData("+٩٩٨٩٠١٢٣٤٥٦٧")]
    public void Anything_else_is_rejected(string? input)
    {
        Assert.False(PhoneNumber.TryNormalize(input, out var phone));
        Assert.Null(phone);
    }
}
