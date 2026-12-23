namespace VetClinic.WebApi.Endpoints;

/// <summary>Has no owner, because a pet cannot be moved to another one (A18).</summary>
public sealed record UpdatePetRequest(
    string? Name,
    string? Species,
    string? Breed,
    string? Sex,
    string? DateOfBirth,
    string? Coloring,
    string? ChipNumber);
