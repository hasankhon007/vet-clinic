using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

/// <summary>Fields of a service that passed the checks.</summary>
internal sealed record CheckedService(
    string Code, string Name, ServiceCategory Category, int DurationMinutes, decimal Price);
