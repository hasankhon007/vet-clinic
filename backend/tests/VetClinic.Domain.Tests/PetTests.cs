using VetClinic.Domain.Pets;

namespace VetClinic.Domain.Tests;

public class PetTests
{
    private static readonly DateOnly Born = new(2020, 5, 17);

    [Fact]
    public void New_pet_stores_trimmed_texts_and_the_normalised_chip_number()
    {
        var ownerId = Guid.NewGuid();

        var pet = new Pet(ownerId, " Rex ", Species.Dog, " Beagle ", Sex.Male, Born, " Brown ", "ab 12");

        Assert.Equal(ownerId, pet.OwnerId);
        Assert.Equal("Rex", pet.Name);
        Assert.Equal("Beagle", pet.Breed);
        Assert.Equal("Brown", pet.Coloring);
        Assert.Equal("AB12", pet.ChipNumber);
        Assert.Null(pet.DeletedAt);
    }

    [Fact]
    public void Pet_without_an_owner_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new Pet(Guid.Empty, "Rex", Species.Dog, "Beagle", Sex.Male, Born, "Brown"));

    [Theory]
    [InlineData(" ", "Beagle", "Brown", Species.Dog, Sex.Male)]
    [InlineData("Max", " ", "Brown", Species.Dog, Sex.Male)]
    [InlineData("Max", "Beagle", " ", Species.Dog, Sex.Male)]
    [InlineData("Max", "Beagle", "Brown", (Species)9, Sex.Male)]
    [InlineData("Max", "Beagle", "Brown", Species.Dog, (Sex)9)]
    public void Invalid_update_is_rejected_and_changes_nothing(
        string name, string breed, string coloring, Species species, Sex sex)
    {
        var pet = new Pet(Guid.NewGuid(), "Rex", Species.Cat, "Persian", Sex.Female, Born, "White", "AB12");

        Assert.ThrowsAny<ArgumentException>(() => pet.Update(name, species, breed, sex, Born, coloring, null));
        Assert.Equal(("Rex", Species.Cat, "Persian", Sex.Female, "White", "AB12"),
            (pet.Name, pet.Species, pet.Breed, pet.Sex, pet.Coloring, pet.ChipNumber));
    }
}
