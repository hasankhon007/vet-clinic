using System.Globalization;
using VetClinic.Domain.Clinic;

namespace VetClinic.Domain.Tests;

public class ClinicTimeZoneTests
{
    private static readonly ClinicTimeZone Tashkent = new("Asia/Tashkent");

    // A16: Tashkent is five hours ahead of UTC all year.
    [Fact]
    public void Day_starts_at_local_midnight() =>
        Assert.Equal(
            new DateTimeOffset(2030, 1, 7, 19, 0, 0, TimeSpan.Zero),
            Tashkent.StartOfDay(new DateOnly(2030, 1, 8)));

    [Theory]
    [InlineData("2030-01-07T18:59:59Z", "2030-01-07")]
    [InlineData("2030-01-07T19:00:00Z", "2030-01-08")]
    public void Date_changes_at_local_midnight(string moment, string date) =>
        Assert.Equal(
            DateOnly.Parse(date, CultureInfo.InvariantCulture),
            Tashkent.DateOf(DateTimeOffset.Parse(moment, CultureInfo.InvariantCulture)));

    [Fact]
    public void Day_before_the_first_possible_moment_starts_at_that_moment() =>
        Assert.Equal(DateTimeOffset.MinValue, Tashkent.StartOfDay(DateOnly.MinValue));

    // The clocks of Santiago jump from 00:00 to 01:00 on this day.
    [Fact]
    public void Day_without_a_midnight_starts_when_the_clocks_have_moved() =>
        Assert.Equal(
            new DateTimeOffset(2024, 9, 8, 4, 0, 0, TimeSpan.Zero),
            new ClinicTimeZone("America/Santiago").StartOfDay(new DateOnly(2024, 9, 8)));

    [Theory]
    [InlineData("Mars/Olympus")]
    [InlineData("")]
    public void Unknown_zone_is_rejected(string id) =>
        Assert.Throws<ArgumentException>(() => new ClinicTimeZone(id));
}
