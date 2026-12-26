namespace VetClinic.WebApi.Endpoints;

public sealed record CreatePetRequest(
    Guid? OwnerId,
    string? Name,
    string? Species,
    string? Breed,
    string? Sex,
    string? DateOfBirth,
    string? Coloring,
    string? ChipNumber);
