using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Catalog;
using VetClinic.Application.Errors;
using VetClinic.Domain.Catalog;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class ServiceStore(AppDbContext dbContext) : IServiceStore
{
    public async Task<IReadOnlyList<ServiceDetails>> ListAsync(bool? isActive, CancellationToken cancellationToken) =>
        await Details(dbContext.Services
                .Where(service => isActive == null || service.IsActive == isActive)
                .OrderBy(service => service.Name)
                .ThenBy(service => service.Id))
            .ToListAsync(cancellationToken);

    public Task<ServiceDetails?> FindDetailsAsync(Guid serviceId, CancellationToken cancellationToken) =>
        Details(dbContext.Services.Where(service => service.Id == serviceId)).SingleOrDefaultAsync(cancellationToken);

    public Task<Service?> FindAsync(Guid serviceId, CancellationToken cancellationToken) =>
        dbContext.Services.SingleOrDefaultAsync(service => service.Id == serviceId, cancellationToken);

    public Task<bool> IsCodeInUseAsync(string code, Guid? exceptServiceId, CancellationToken cancellationToken) =>
        dbContext.Services.AnyAsync(
            service => service.Code == code && service.Id != exceptServiceId, cancellationToken);

    public Task AddAsync(Service service, CancellationToken cancellationToken)
    {
        dbContext.Services.Add(service);
        return SaveChangesAsync(cancellationToken);
    }

    // The check before saving can be passed by two requests at once, so the database has the last word.
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ServiceConfiguration.UniqueCodeIndex,
        })
        {
            throw new ConflictException("This code belongs to another service.");
        }
    }

    private static IQueryable<ServiceDetails> Details(IQueryable<Service> services) =>
        services.AsNoTracking().Select(service => new ServiceDetails(
            service.Id,
            service.Code,
            service.Name,
            service.Category,
            service.DurationMinutes,
            service.Price,
            service.IsActive));
}
