using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

public sealed record PetDetails(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string Name,
    Species Species,
    string Breed,
    Sex Sex,
    DateOnly DateOfBirth,
    string Coloring,
    string? ChipNumber,
    bool IsDeleted);
