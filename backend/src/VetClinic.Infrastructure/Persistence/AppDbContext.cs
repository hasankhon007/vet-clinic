using Microsoft.EntityFrameworkCore;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Owner> Owners => Set<Owner>();

    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<Medication> Medications => Set<Medication>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<LineItem> LineItems => Set<LineItem>();

    public DbSet<Prescription> Prescriptions => Set<Prescription>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    // The overloads without the flag call these two.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectChangedAuditEntries();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RejectChangedAuditEntries();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Needed by the index that serves the partial name search of pets.
        modelBuilder.HasPostgresExtension("pg_trgm");
        // Needed by the constraint that keeps the appointments of a veterinarian apart (BR-4).
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    // BR-3. A trigger in the database does the same for changes that do not come through here.
    private void RejectChangedAuditEntries()
    {
        if (ChangeTracker.Entries<AuditEntry>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit entries cannot be changed or deleted.");
        }
    }
}
