namespace VetClinic.Application.Owners;

/// <summary>What the administrator enters for a new or changed owner, not yet checked.</summary>
public sealed record OwnerFields(string? FullName, string? Phone, string? Email);
