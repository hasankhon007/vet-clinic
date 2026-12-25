using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

/// <summary>Reads and stores services. Implemented in Infrastructure.</summary>
public interface IServiceStore
{
    /// <summary>All services by name, or only those with the given active flag.</summary>
    Task<IReadOnlyList<ServiceDetails>> ListAsync(bool? isActive, CancellationToken cancellationToken);

    Task<ServiceDetails?> FindDetailsAsync(Guid serviceId, CancellationToken cancellationToken);

    /// <summary>The service to change. <see cref="SaveChangesAsync"/> stores the changes.</summary>
    Task<Service?> FindAsync(Guid serviceId, CancellationToken cancellationToken);

    /// <summary>Whether a service other than the excepted one, active or not, has this code (A12).</summary>
    Task<bool> IsCodeInUseAsync(string code, Guid? exceptServiceId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another service has the code.</exception>
    Task AddAsync(Service service, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another service has the code.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
