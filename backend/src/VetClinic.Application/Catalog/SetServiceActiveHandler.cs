using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

/// <summary>Activates or deactivates a service (BR-17). Asking for the state it already has changes nothing.</summary>
public sealed class SetServiceActiveHandler(IServiceStore services)
{
    public async Task<ServiceDetails> HandleAsync(Guid serviceId, bool isActive, CancellationToken cancellationToken)
    {
        var service = await services.FindAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");

        if (isActive)
        {
            service.Activate();
        }
        else
        {
            service.Deactivate();
        }

        await services.SaveChangesAsync(cancellationToken);

        return await services.FindDetailsAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");
    }
}
