namespace VetClinic.Application.Employees;

/// <summary>What staff may see of a veterinarian, for booking and filtering.</summary>
public sealed record VeterinarianSummary(Guid Id, string FullName, bool IsActive);
