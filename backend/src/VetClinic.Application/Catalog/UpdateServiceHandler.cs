using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

public sealed class UpdateServiceHandler(IServiceStore services)
{
    public async Task<ServiceDetails> HandleAsync(
        Guid serviceId, ServiceFields input, CancellationToken cancellationToken)
    {
        var service = await services.FindAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");

        var fields = CatalogInput.Check(input);
        if (await services.IsCodeInUseAsync(fields.Code, serviceId, cancellationToken))
        {
            throw new ConflictException("This code belongs to another service.");
        }

        service.Update(
            fields.Code, fields.Name, fields.Category, fields.DurationMinutes, fields.Price);
        await services.SaveChangesAsync(cancellationToken);

        return await services.FindDetailsAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");
    }
}
