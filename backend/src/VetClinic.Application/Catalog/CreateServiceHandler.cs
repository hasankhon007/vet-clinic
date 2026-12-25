using VetClinic.Application.Errors;
using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

public sealed class CreateServiceHandler(IServiceStore services)
{
    public async Task<ServiceDetails> HandleAsync(ServiceFields input, CancellationToken cancellationToken)
    {
        var fields = CatalogInput.Check(input);
        if (await services.IsCodeInUseAsync(fields.Code, exceptServiceId: null, cancellationToken))
        {
            throw new ConflictException("This code belongs to another service.");
        }

        var service = new Service(
            fields.Code, fields.Name, fields.Category, fields.DurationMinutes, fields.Price);
        await services.AddAsync(service, cancellationToken);

        return await services.FindDetailsAsync(service.Id, cancellationToken)
            ?? throw new NotFoundException("The service does not exist.");
    }
}
