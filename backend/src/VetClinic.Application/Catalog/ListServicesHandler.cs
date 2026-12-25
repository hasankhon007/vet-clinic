namespace VetClinic.Application.Catalog;

public sealed class ListServicesHandler(IServiceStore services)
{
    public Task<IReadOnlyList<ServiceDetails>> HandleAsync(bool? isActive, CancellationToken cancellationToken) =>
        services.ListAsync(isActive, cancellationToken);
}
