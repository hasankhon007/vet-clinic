using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using VetClinic.Application.Auth;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.Infrastructure.Persistence.Seeding;
using VetClinic.IntegrationTests;
using VetClinic.WebApi.Endpoints;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace VetClinic.IntegrationTests;

/// <summary>The API on a real PostgreSQL database. One container is shared by the whole test run.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();
    private WebApplicationFactory<Program>? _factory;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The fixture is not initialised.");

    public string ConnectionString => _database.GetConnectionString();

    /// <summary>Password of the seeded accounts and of the accounts that tests create. New on every run.</summary>
    public string Password { get; } = RandomText();

    private string SigningKey { get; } = RandomText();

    public HttpClient CreateClient() => Factory.CreateClient();

    /// <summary>A client that is signed in as the seeded account of this role.</summary>
    public Task<HttpClient> CreateClientAsync(Role role) => SignedInAsync(CreateClient(), SeededEmail(role));

    /// <summary>Signs in and makes the client send the token. Works for clients of derived factories too.</summary>
    public async Task<HttpClient> SignedInAsync(HttpClient client, string email)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password), cancellationToken);
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    public static string SeededEmail(Role role) => role switch
    {
        Role.Administrator => DevelopmentAccounts.AdministratorEmail,
        Role.Veterinarian => DevelopmentAccounts.VeterinarianEmail,
        _ => DevelopmentAccounts.PetOwnerEmail,
    };

    /// <summary>Stores a new account, with an employee record for staff, for a test that changes it.</summary>
    public async Task<User> CreateUserAsync(Role role, bool withEmployee = true)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHashing>();

        var user = new User($"{Guid.NewGuid():N}@test.local", passwords.Hash(Password), role);
        dbContext.Users.Add(user);
        if (withEmployee && role != Role.PetOwner)
        {
            dbContext.Employees.Add(new Employee("Test Employee", user));
        }

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user;
    }

    /// <summary>Stores a new veterinarian and returns the employee ID.</summary>
    public async Task<Guid> CreateVeterinarianAsync()
    {
        var user = await CreateUserAsync(Role.Veterinarian);
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Employees.Where(employee => employee.UserId == user.Id)
            .Select(employee => employee.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stores a new pet with a new owner.</summary>
    public async Task<Pet> CreatePetAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Random, because the database is shared by the whole run and the number must be unique.
        var phone = "+1" + Random.Shared.NextInt64(1_000_000_000, 10_000_000_000).ToString(CultureInfo.InvariantCulture);
        var owner = new Owner($"Owner {phone}", phone);
        var pet = new Pet(owner.Id, "Rex", Species.Dog, "Beagle", Sex.Male, new DateOnly(2020, 5, 17), "Brown", today: new DateOnly(2026, 1, 1));
        dbContext.Owners.Add(owner);
        dbContext.Pets.Add(pet);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return pet;
    }

    /// <summary>
    /// Stores an appointment of a pet, or of a new one, in any status, without the transitions that would lead there. It may start
    /// in the past. The seeded administrator is responsible for it.
    /// </summary>
    public async Task<Guid> CreateAppointmentAsync(
        AppointmentStatus status, Guid veterinarianId, DateTimeOffset startTime, int durationMinutes = 30, Guid? petId = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var bookedPetId = petId ?? (await CreatePetAsync()).Id;
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var administratorId = await (
            from employee in dbContext.Employees
            join user in dbContext.Users on employee.UserId equals user.Id
            where user.Email == DevelopmentAccounts.AdministratorEmail
            select employee.Id).SingleAsync(cancellationToken);

        var appointment = new Appointment(
            bookedPetId, veterinarianId, administratorId, startTime, durationMinutes, "Limping", now: startTime);
        dbContext.Appointments.Add(appointment);
        // The status is part of the overlap rule, so it is set before the row is written.
        dbContext.Entry(appointment).Property(stored => stored.Status).CurrentValue = status;
        await dbContext.SaveChangesAsync(cancellationToken);
        return appointment.Id;
    }

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        // Development applies the migrations at startup. UseSetting wins over an exported .env.
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Database", ConnectionString)
            .UseSetting("Jwt:SigningKey", SigningKey)
            .UseSetting("Seed:Password", Password));
        // Started here, so that derived factories find the schema and the seeded accounts already there.
        _ = _factory.Services;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    private static string RandomText() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
