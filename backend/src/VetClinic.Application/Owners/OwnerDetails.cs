namespace VetClinic.Application.Owners;

/// <param name="LoginEmail">The address the owner signs in with, or null when they have no login.</param>
public sealed record OwnerDetails(
    Guid Id, string FullName, string Phone, string? Email, string? LoginEmail, bool IsDeleted);
