using Microsoft.EntityFrameworkCore;
using VetClinic.Domain.Appointments;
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Needed by the index that serves the partial name search of pets.
        modelBuilder.HasPostgresExtension("pg_trgm");
        // Needed by the constraint that keeps the appointments of a veterinarian apart (BR-4).
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
