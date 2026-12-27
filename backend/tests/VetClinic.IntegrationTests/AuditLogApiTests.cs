using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class AuditLogApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // A4
    [Fact]
    public async Task Booking_is_recorded_and_rescheduling_is_not()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var appointment = await BookAsync(admin);

        var reschedule = await admin.PutAsJsonAsync(
            $"/api/appointments/{appointment.Id}",
            new RescheduleAppointmentRequest(appointment.VeterinarianId, Text(Slot.AddHours(1)), 45, "Coughing"),
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, reschedule.StatusCode);
        var entry = Assert.Single(await AuditAsync(admin, appointment.Id));
        Assert.Equal(
            new AuditEntryResponse(
                entry.Id, me.Id, "Seeded Administrator", FixedTimeApi.Now, "Booked", null, "Scheduled", null),
            entry);
    }

    // AC-6: with a reason the rollback succeeds. The clock stands still, so the order does not come from the time.
    [Fact]
    public async Task Audit_log_has_the_changes_of_one_appointment_the_oldest_first()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var appointment = await BookAsync(admin);
        var other = await BookAsync(admin);

        await MoveAsync(admin, appointment.Id, "CheckedIn", null);
        await MoveAsync(admin, other.Id, "CheckedIn", null);
        await MoveAsync(admin, appointment.Id, "Scheduled", "Wrong pet");
        await MoveAsync(admin, appointment.Id, "Cancelled", "Owner called");

        (string?, string?, string?)[] expected =
        [
            (null, "Scheduled", null),
            ("Scheduled", "CheckedIn", null),
            ("CheckedIn", "Scheduled", "Wrong pet"),
            ("Scheduled", "Cancelled", "Owner called"),
        ];
        Assert.Equal(
            expected,
            (await AuditAsync(admin, appointment.Id)).Select(entry => (entry.OldValue, entry.NewValue, entry.Reason)));
    }

    [Fact]
    public async Task Unknown_appointment_returns_404()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);

        var response = await admin.GetAsync($"/api/appointments/{Guid.NewGuid()}/audit", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // BR-18, A5
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Audit_log_is_read_by_administrators_only(Role? role, HttpStatusCode expected)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var appointment = await BookAsync(admin);
        using var client = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();

        var response = await client.GetAsync($"/api/appointments/{appointment.Id}/audit", Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    // BR-3
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Changing_or_deleting_an_entry_through_the_context_fails(bool delete, bool synchronous)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var appointment = await BookAsync(admin);
        var before = await AuditAsync(admin, appointment.Id);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await dbContext.AuditEntries.SingleAsync(entry => entry.AppointmentId == appointment.Id, Cancellation);

        if (delete)
        {
            dbContext.Remove(entry);
        }
        else
        {
            dbContext.Entry(entry).Property(stored => stored.Reason).CurrentValue = "Changed";
        }

        if (synchronous)
        {
            Assert.Throws<InvalidOperationException>(() => dbContext.SaveChanges());
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => dbContext.SaveChangesAsync(Cancellation));
        }

        Assert.Equal(before, await AuditAsync(admin, appointment.Id));
    }

    // BR-3
    [Theory]
    [InlineData("""UPDATE "AuditEntries" SET "Reason" = 'Changed' WHERE "AppointmentId" = {0}""")]
    [InlineData("""DELETE FROM "AuditEntries" WHERE "AppointmentId" = {0}""")]
    [InlineData("""TRUNCATE "AuditEntries" """)]
    public async Task Changing_or_deleting_an_entry_with_SQL_fails(string sql)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var appointment = await BookAsync(admin);
        var before = await AuditAsync(admin, appointment.Id);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync(sql, [appointment.Id], Cancellation));

        Assert.Equal("Audit entries cannot be changed or deleted.", exception.MessageText);
        Assert.Equal(before, await AuditAsync(admin, appointment.Id));
    }

    // BR-3
    [Fact]
    public async Task No_route_changes_audit_entries()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var appointment = await BookAsync(admin);
        var before = await AuditAsync(admin, appointment.Id);
        var url = $"/api/appointments/{appointment.Id}/audit";

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            using var request = new HttpRequestMessage(method, url);
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.SendAsync(request, Cancellation)).StatusCode);
        }

        var methods = api.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.Contains("audit", StringComparison.OrdinalIgnoreCase))
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods);
        Assert.Equal(["GET"], methods);
        Assert.Equal(before, await AuditAsync(admin, appointment.Id));
    }

    private static string Text(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);

    private static async Task<List<AuditEntryResponse>> AuditAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<List<AuditEntryResponse>>($"/api/appointments/{id}/audit", Cancellation))!;

    private static async Task MoveAsync(HttpClient client, Guid id, string to, string? reason)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to, reason), Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Books a new pet with a new veterinarian, so that no other test has the slot.</summary>
    private async Task<AppointmentResponse> BookAsync(HttpClient admin)
    {
        var pet = await api.CreatePetAsync();
        var request = new BookAppointmentRequest(
            pet.Id, await api.CreateVeterinarianAsync(), Text(Slot), 30, "Limping");
        var response = await admin.PostAsJsonAsync("/api/appointments", request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
    }
}
