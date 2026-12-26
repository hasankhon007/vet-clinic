using VetClinic.Domain.Pets;

namespace VetClinic.Domain.Tests;

public class PetTests
{
    private static readonly DateOnly Born = new(2020, 5, 17);
    private static readonly DateOnly Today = new(2026, 1, 15);

    [Fact]
    public void New_pet_stores_trimmed_texts_and_the_normalised_chip_number()
    {
        var ownerId = Guid.NewGuid();

        var pet = new Pet(ownerId, " Rex ", Species.Dog, " Beagle ", Sex.Male, Born, " Brown ", Today, "ab 12");

        Assert.Equal(ownerId, pet.OwnerId);
        Assert.Equal("Rex", pet.Name);
        Assert.Equal("Beagle", pet.Breed);
        Assert.Equal("Brown", pet.Coloring);
        Assert.Equal("AB12", pet.ChipNumber);
        Assert.Null(pet.DeletedAt);
    }

    [Fact]
    public void Pet_without_an_owner_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new Pet(Guid.Empty, "Rex", Species.Dog, "Beagle", Sex.Male, Born, "Brown", Today));

    [Theory]
    [InlineData(" ", "Beagle", "Brown", Species.Dog, Sex.Male)]
    [InlineData("Max", " ", "Brown", Species.Dog, Sex.Male)]
    [InlineData("Max", "Beagle", " ", Species.Dog, Sex.Male)]
    [InlineData("Max", "Beagle", "Brown", (Species)9, Sex.Male)]
    [InlineData("Max", "Beagle", "Brown", Species.Dog, (Sex)9)]
    public void Invalid_update_is_rejected_and_changes_nothing(
        string name, string breed, string coloring, Species species, Sex sex)
    {
        var pet = new Pet(Guid.NewGuid(), "Rex", Species.Cat, "Persian", Sex.Female, Born, "White", Today, "AB12");

        Assert.ThrowsAny<ArgumentException>(() => pet.Update(name, species, breed, sex, Born, coloring, null, Today));
        Assert.Equal(("Rex", Species.Cat, "Persian", Sex.Female, "White", "AB12"),
            (pet.Name, pet.Species, pet.Breed, pet.Sex, pet.Coloring, pet.ChipNumber));
    }

    // BR-21
    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Pet_may_be_born_today_but_not_later(int daysFromToday, bool allowed)
    {
        var born = Today.AddDays(daysFromToday);

        Assert.Equal(allowed, Pet.MayBeBornOn(born, Today));
    }

    // BR-21
    [Fact]
    public void Date_of_birth_in_the_future_is_rejected_on_creation_and_update()
    {
        var tomorrow = Today.AddDays(1);
        var pet = new Pet(Guid.NewGuid(), "Rex", Species.Dog, "Beagle", Sex.Male, Born, "Brown", Today);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Pet(Guid.NewGuid(), "Rex", Species.Dog, "Beagle", Sex.Male, tomorrow, "Brown", Today));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => pet.Update("Max", Species.Dog, "Beagle", Sex.Male, tomorrow, "Brown", null, Today));
        Assert.Equal(("Rex", Born), (pet.Name, pet.DateOfBirth));
    }

    // BR-15
    [Fact]
    public void Deleted_pet_keeps_its_data_and_cannot_be_changed_again()
    {
        var pet = new Pet(Guid.NewGuid(), "Rex", Species.Dog, "Beagle", Sex.Male, Born, "Brown", Today, "AB12");
        var deletedAt = new DateTimeOffset(2026, 1, 15, 14, 0, 0, TimeSpan.FromHours(5));

        pet.Delete(deletedAt);

        Assert.Throws<InvalidOperationException>(
            () => pet.Update("Max", Species.Dog, "Beagle", Sex.Male, Born, "Brown", null, Today));
        Assert.Throws<InvalidOperationException>(() => pet.Delete(deletedAt.AddDays(1)));
        Assert.Equal(("Rex", "AB12"), (pet.Name, pet.ChipNumber));
        Assert.Equal((deletedAt, TimeSpan.Zero), (pet.DeletedAt!.Value, pet.DeletedAt.Value.Offset));
    }
}
