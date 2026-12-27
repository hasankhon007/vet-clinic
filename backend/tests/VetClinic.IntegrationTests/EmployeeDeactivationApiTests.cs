using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class EmployeeDeactivationApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Now = FixedTimeApi.Now;

    // AC-14, BR-20
    [Theory]
    [InlineData(Role.Veterinarian)]
    [InlineData(Role.Administrator)]
    public async Task Deactivated_employee_cannot_sign_in_and_the_issued_token_returns_401(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var (user, employeeId) = await CreateEmployeeAsync(role);
        using var employee = await api.SignedInAsync(api.CreateClient(), user.Email);
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync("/api/auth/me", Cancellation)).StatusCode);

        var response = await DeactivateAsync(admin, employeeId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var deactivated = await response.Content.ReadFromJsonAsync<EmployeeResponse>(Cancellation);
        Assert.Equal(employeeId, deactivated!.Id);
        Assert.False(deactivated.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, (await employee.GetAsync("/api/auth/me", Cancellation)).StatusCode);
        using var anonymous = api.CreateClient();
        var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(user.Email, api.Password), Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    // BR-20
    [Fact]
    public async Task Booking_or_rescheduling_to_a_deactivated_veterinarian_returns_409()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var (_, deactivatedId) = await CreateEmployeeAsync(Role.Veterinarian);
        var other = await api.CreateVeterinarianAsync();
        var pet = await api.CreatePetAsync();
        var appointmentId = await api.CreateAppointmentAsync(AppointmentStatus.Scheduled, other, Now.AddDays(1));
        (await DeactivateAsync(admin, deactivatedId)).EnsureSuccessStatusCode();

        var booking = await admin.PostAsJsonAsync(
            "/api/appointments",
            new BookAppointmentRequest(pet.Id, deactivatedId, "2030-01-09T10:00:00Z", 30, "Limping"),
            Cancellation);
        var rescheduling = await admin.PutAsJsonAsync(
            $"/api/appointments/{appointmentId}",
            new RescheduleAppointmentRequest(deactivatedId, "2030-01-09T11:00:00Z", 30, "Limping"),
            Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, booking.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rescheduling.StatusCode);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        Assert.False(await Database(scope).Appointments.AnyAsync(
            appointment => appointment.VeterinarianId == deactivatedId, Cancellation));
    }

    // BR-20
    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.CheckedIn)]
    [InlineData(AppointmentStatus.InProgress)]
    [InlineData(AppointmentStatus.OnHold)]
    [InlineData(AppointmentStatus.Ready)]
    [InlineData(AppointmentStatus.Paid)]
    public async Task Veterinarian_with_an_open_appointment_returns_409_and_stays_active(AppointmentStatus status)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var (user, veterinarianId) = await CreateEmployeeAsync(Role.Veterinarian);
        await api.CreateAppointmentAsync(status, veterinarianId, Now);

        var response = await DeactivateAsync(admin, veterinarianId);

        await AssertConflictAsync(response, "not closed or cancelled");
        Assert.True(await IsActiveAsync(veterinarianId));
        using var stillSignsIn = await api.SignedInAsync(api.CreateClient(), user.Email);
    }

    [Fact]
    public async Task Veterinarian_with_only_closed_and_cancelled_appointments_is_deactivated()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarianId = await api.CreateVeterinarianAsync();
        await api.CreateAppointmentAsync(AppointmentStatus.Closed, veterinarianId, Now);
        await api.CreateAppointmentAsync(AppointmentStatus.Cancelled, veterinarianId, Now.AddHours(1));

        var response = await DeactivateAsync(admin, veterinarianId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await IsActiveAsync(veterinarianId));
    }

    // BR-20
    [Fact]
    public async Task Last_active_administrator_returns_409_until_another_one_is_active()
    {
        await using var factory = ApiWithOwnDatabase();
        using var admin = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));
        var adminId = await OwnEmployeeIdAsync(admin);
        // A deactivated administrator does not count.
        var former = await CreateAdministratorAsync(admin);
        (await DeactivateAsync(admin, former.Id)).EnsureSuccessStatusCode();

        await AssertConflictAsync(await DeactivateAsync(admin, adminId), "last active administrator");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me", Cancellation)).StatusCode);

        await CreateAdministratorAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await DeactivateAsync(admin, adminId)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/auth/me", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Two_administrators_deactivating_each_other_at_once_leave_one_active()
    {
        await using var factory = ApiWithOwnDatabase();
        using var first = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));
        var firstId = await OwnEmployeeIdAsync(first);
        var created = await CreateAdministratorAsync(first);
        using var second = await api.SignedInAsync(factory.CreateClient(), created.Email);

        var responses = await Task.WhenAll(DeactivateAsync(first, created.Id), DeactivateAsync(second, firstId));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        // 401 when the other request has finished before this one checks the account.
        Assert.Single(
            responses, response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Unauthorized);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(1, await Database(scope).Employees.CountAsync(
            employee => employee.Role == Role.Administrator && employee.IsActive, Cancellation));
    }

    // Makes the race of the test above happen every time.
    [Fact]
    public async Task Deactivating_an_administrator_waits_for_the_deactivation_of_another_in_progress()
    {
        await using var factory = ApiWithOwnDatabase();
        using var admin = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));
        var adminId = await OwnEmployeeIdAsync(admin);
        var other = await CreateAdministratorAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var deactivation = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Employees.Where(employee => employee.Id == other.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);

        var pending = DeactivateAsync(admin, adminId);
        await WaitUntilBlockedAsync(pending, dbContext);
        await deactivation.CommitAsync(Cancellation);

        await AssertConflictAsync(await pending, "last active administrator");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Deactivation_waits_for_a_booking_of_the_veterinarian_in_progress()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarianId = await api.CreateVeterinarianAsync();
        var pet = await api.CreatePetAsync();
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var booking = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {veterinarianId} FOR UPDATE""", Cancellation);
        dbContext.Appointments.Add(
            new Appointment(pet.Id, veterinarianId, veterinarianId, Now, 30, "Limping", Now));
        await dbContext.SaveChangesAsync(Cancellation);

        var pending = DeactivateAsync(admin, veterinarianId);
        await WaitUntilBlockedAsync(pending, dbContext);
        await booking.CommitAsync(Cancellation);

        await AssertConflictAsync(await pending, "not closed or cancelled");
        Assert.True(await IsActiveAsync(veterinarianId));
    }

    // BR-20. The other order of the test above.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Booking_or_rescheduling_waits_for_a_deactivation_in_progress_and_returns_409(bool reschedule)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var veterinarianId = await api.CreateVeterinarianAsync();
        var pet = await api.CreatePetAsync();
        var appointmentId = await api.CreateAppointmentAsync(
            AppointmentStatus.Scheduled, await api.CreateVeterinarianAsync(), Now.AddDays(1));
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var deactivation = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {veterinarianId} FOR UPDATE""", Cancellation);
        await dbContext.Employees.Where(employee => employee.Id == veterinarianId)
            .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);

        var pending = reschedule
            ? admin.PutAsJsonAsync(
                $"/api/appointments/{appointmentId}",
                new RescheduleAppointmentRequest(veterinarianId, "2030-01-09T10:00:00Z", 30, "Limping"),
                Cancellation)
            : admin.PostAsJsonAsync(
                "/api/appointments",
                new BookAppointmentRequest(pet.Id, veterinarianId, "2030-01-09T10:00:00Z", 30, "Limping"),
                Cancellation);
        await WaitUntilBlockedAsync(pending, dbContext);
        await deactivation.CommitAsync(Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, (await pending).StatusCode);
        Assert.False(await dbContext.Appointments.AnyAsync(
            appointment => appointment.VeterinarianId == veterinarianId, Cancellation));
    }

    // BR-20
    [Fact]
    public async Task Booking_and_deactivating_a_veterinarian_at_once_let_only_one_succeed()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var veterinarianId = await api.CreateVeterinarianAsync();
        var pet = await api.CreatePetAsync();

        var booking = admin.PostAsJsonAsync(
            "/api/appointments",
            new BookAppointmentRequest(pet.Id, veterinarianId, "2030-01-09T10:00:00Z", 30, "Limping"),
            Cancellation);
        var deactivation = DeactivateAsync(admin, veterinarianId);
        await Task.WhenAll(booking, deactivation);

        var booked = (await booking).StatusCode == HttpStatusCode.Created;
        Assert.Equal(booked ? HttpStatusCode.Created : HttpStatusCode.Conflict, (await booking).StatusCode);
        Assert.Equal(booked ? HttpStatusCode.Conflict : HttpStatusCode.OK, (await deactivation).StatusCode);
        Assert.Equal(booked, await IsActiveAsync(veterinarianId));
        await using var scope = api.Factory.Services.CreateAsyncScope();
        Assert.Equal(booked, await Database(scope).Appointments.AnyAsync(
            appointment => appointment.VeterinarianId == veterinarianId, Cancellation));
    }

    [Fact]
    public async Task Deactivating_again_returns_409_and_an_unknown_employee_404()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var (_, administratorId) = await CreateEmployeeAsync(Role.Administrator);
        var veterinarianId = await api.CreateVeterinarianAsync();

        foreach (var id in new[] { administratorId, veterinarianId })
        {
            (await DeactivateAsync(admin, id)).EnsureSuccessStatusCode();
            await AssertConflictAsync(await DeactivateAsync(admin, id), "already deactivated");
        }

        Assert.Equal(HttpStatusCode.NotFound, (await DeactivateAsync(admin, Guid.NewGuid())).StatusCode);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_deactivate_an_employee(Role? role, HttpStatusCode expected)
    {
        var veterinarianId = await api.CreateVeterinarianAsync();
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var response = await DeactivateAsync(client, veterinarianId);

        Assert.Equal(expected, response.StatusCode);
        Assert.True(await IsActiveAsync(veterinarianId));
    }

    private static Task<HttpResponseMessage> DeactivateAsync(HttpClient client, Guid employeeId) =>
        client.PostAsync($"/api/employees/{employeeId}/deactivate", content: null, Cancellation);

    private static AppDbContext Database(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<AppDbContext>();

    /// <summary>
    /// The API on a database of its own, where the seeded administrator is the only one. Other tests add
    /// administrators to the shared database.
    /// </summary>
    private WebApplicationFactory<Program> ApiWithOwnDatabase()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(api.ConnectionString)
        {
            Database = $"deactivation_{Guid.NewGuid():N}",
        }.ConnectionString;
        return api.Factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Database", connectionString));
    }

    private async Task<EmployeeResponse> CreateAdministratorAsync(HttpClient admin)
    {
        var request = new CreateEmployeeRequest(
            "Second Administrator", "Administrator", null, $"{Guid.NewGuid():N}@test.local", api.Password);
        var response = await admin.PostAsJsonAsync("/api/employees", request, Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<EmployeeResponse>(Cancellation))!;
    }

    private static async Task<Guid> OwnEmployeeIdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!.EmployeeId!.Value;

    private async Task<(User User, Guid EmployeeId)> CreateEmployeeAsync(Role role)
    {
        var user = await api.CreateUserAsync(role);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var employeeId = await Database(scope).Employees.Where(employee => employee.UserId == user.Id)
            .Select(employee => employee.Id)
            .SingleAsync(Cancellation);
        return (user, employeeId);
    }

    private async Task<bool> IsActiveAsync(Guid employeeId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return await Database(scope).Employees.Where(employee => employee.Id == employeeId)
            .Select(employee => employee.IsActive)
            .SingleAsync(Cancellation);
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response, string detail)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Contains(detail, problem.GetProperty("detail").GetString());
    }

    private static async Task WaitUntilBlockedAsync(Task request, AppDbContext dbContext)
    {
        while (!request.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(request.IsCompleted);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;
}
