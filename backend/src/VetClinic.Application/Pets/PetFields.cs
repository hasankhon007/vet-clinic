namespace VetClinic.Application.Pets;

/// <summary>What the administrator enters for a new or changed pet, not yet checked. The owner is separate (A18).</summary>
/// <param name="DateOfBirth">A calendar date as yyyy-MM-dd.</param>
public sealed record PetFields(
    string? Name,
    string? Species,
    string? Breed,
    string? Sex,
    string? DateOfBirth,
    string? Coloring,
    string? ChipNumber);
