using Microsoft.EntityFrameworkCore;

namespace VetClinic.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
