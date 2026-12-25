using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

public sealed record ServiceDetails(
    Guid Id,
    string Code,
    string Name,
    ServiceCategory Category,
    int DurationMinutes,
    decimal Price,
    bool IsActive);
