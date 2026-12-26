using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

public sealed class GetServiceHandler(IServiceStore services)
{
    public async Task<ServiceDetails> HandleAsync(Guid serviceId, CancellationToken cancellationToken) =>
        await services.FindDetailsAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");
}
