namespace VetClinic.WebApi.Endpoints;

public sealed record PetResponse(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string Name,
    string Species,
    string Breed,
    string Sex,
    DateOnly DateOfBirth,
    string Coloring,
    string? ChipNumber,
    bool IsDeleted);
