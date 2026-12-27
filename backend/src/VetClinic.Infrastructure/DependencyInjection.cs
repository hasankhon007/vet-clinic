using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using VetClinic.Application.Appointments;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Catalog;
using VetClinic.Application.Employees;
using VetClinic.Application.Owners;
using VetClinic.Application.Pets;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Clinic;
using VetClinic.Infrastructure.Auth;
using VetClinic.Infrastructure.Persistence;
using VetClinic.Infrastructure.Persistence.Seeding;

namespace VetClinic.Infrastructure;

public static class DependencyInjection
{
    private const string ConnectionStringName = "Database";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The database connection string is missing. Set the ConnectionStrings__{ConnectionStringName} environment variable (see .env.example).");
        }

        services.AddSingleton(ReadClinicTimeZone(configuration));
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IEmployeeStore, EmployeeStore>();
        services.AddScoped<IOwnerStore, OwnerStore>();
        services.AddScoped<IPetStore, PetStore>();
        services.AddScoped<IServiceStore, ServiceStore>();
        services.AddScoped<IMedicationStore, MedicationStore>();
        services.AddScoped<IAppointmentStore, AppointmentStore>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<DevelopmentSeeder>();
        services.AddScoped<DevelopmentRecordSeeder>();
        services.AddJwtAuthentication(JwtSettings.From(configuration));

        return services;
    }

    private static ClinicTimeZone ReadClinicTimeZone(IConfiguration configuration)
    {
        var id = configuration["Clinic:TimeZone"];
        try
        {
            return new ClinicTimeZone(string.IsNullOrWhiteSpace(id) ? ClinicTimeZone.DefaultId : id);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                "The clinic time zone is invalid. Set the Clinic__TimeZone environment variable to an IANA time zone ID, such as Asia/Tashkent (see .env.example).",
                exception);
        }
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }

    public static async Task SeedDevelopmentDataAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<DevelopmentRecordSeeder>().SeedAsync(cancellationToken);
    }

    private static void AddJwtAuthentication(this IServiceCollection services, JwtSettings settings)
    {
        services.AddSingleton(settings);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHashing, PasswordHashing>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = JwtSettings.Issuer,
                ValidAudience = JwtSettings.Audience,
                IssuerSigningKey = settings.SigningKey,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                NameClaimType = AccountClaims.UserId,
                RoleClaimType = AccountClaims.Role,
            };
            options.Events = new JwtBearerEvents { OnTokenValidated = AccountCheck.RunAsync };
        });
    }
}
