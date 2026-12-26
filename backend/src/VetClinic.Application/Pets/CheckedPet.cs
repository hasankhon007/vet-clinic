using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

/// <summary>Fields of a pet that passed the checks.</summary>
internal sealed record CheckedPet(
    string Name,
    Species Species,
    string Breed,
    Sex Sex,
    DateOnly DateOfBirth,
    string Coloring,
    string? ChipNumber);
