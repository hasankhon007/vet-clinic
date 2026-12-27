using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;
using static VetClinic.Domain.Appointments.AppointmentStatus;

namespace VetClinic.IntegrationTests;

/// <summary>Payments, the balance and closing. Every test has its own veterinarian and price list items.</summary>
public class PaymentApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    public static TheoryData<AppointmentStatus> StatusesOtherThanReady =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != Ready)];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // AC-7, BR-8, BR-11
    [Fact]
    public async Task After_100_00_of_201_00_the_balance_is_101_00_and_101_01_returns_409()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        var before = await GetAsync(staff.Administrator, id);

        var paid = await PaidAsync(staff, id, 100.00m);
        var problem = await AssertRefusedAsync(
            staff, id, () => PayAsync(staff.Administrator, id, 101.01m), HttpStatusCode.Conflict);

        Assert.Equal((201.00m, 201.00m, true), (before.Total, before.Balance, before.CanRecordPayment));
        Assert.Empty(before.Payments);
        Assert.Equal((201.00m, 101.00m, true), (paid.Total, paid.Balance, paid.CanRecordPayment));
        Assert.Equal("The amount is larger than the balance of 101.00.", problem.GetProperty("detail").GetString());
    }

    // A13, BR-2
    [Fact]
    public async Task Payments_have_the_server_time_and_recorder_and_are_each_recorded_in_the_audit_log()
    {
        using var staff = await StaffAsync();
        var me = (await staff.Administrator.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var id = await ReadyAsync(staff);
        var entriesBefore = (await AuditAsync(staff, id)).Count;

        await PaidAsync(staff, id, 100m);
        var appointment = await PaidAsync(staff, id, 101.00m);

        Assert.Equal((0m, false), (appointment.Balance, appointment.CanRecordPayment));
        Assert.Equal([100m, 101m], appointment.Payments.Select(payment => payment.Amount));
        Assert.All(appointment.Payments, payment => Assert.Equal(
            (FixedTimeApi.Now, me.EmployeeId!.Value), (payment.Date, payment.RecordedById)));
        Assert.All(appointment.Payments, payment => Assert.NotEmpty(payment.RecordedByName));
        var entries = (await AuditAsync(staff, id)).Skip(entriesBefore).ToList();
        Assert.Equal(
            [
                ("PaymentRecorded", "Balance 201.00", "Paid 100.00, balance 101.00"),
                ("PaymentRecorded", "Balance 101.00", "Paid 101.00, balance 0.00"),
            ],
            entries.Select(entry => (entry.Action, entry.OldValue!, entry.NewValue!)));
        Assert.All(entries, entry => Assert.Equal((me.Id, FixedTimeApi.Now), (entry.UserId, entry.Time)));
        // The veterinarian reads the payments, but may not add one.
        var read = await GetAsync(staff.AssignedVeterinarian, id);
        Assert.Equal((0m, 2, false), (read.Balance, read.Payments.Count, read.CanRecordPayment));
    }

    // T4, AC-5
    [Fact]
    public async Task T4_returns_409_while_something_is_owed_and_succeeds_once_the_balance_is_zero()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        await PaidAsync(staff, id, 200.99m);

        var problem = await AssertRefusedAsync(
            staff, id, () => MoveAsync(staff.Administrator, id, Paid), HttpStatusCode.Conflict);
        await PaidAsync(staff, id, 0.01m);
        var paid = await MovedAsync(staff.Administrator, id, Paid);
        var closed = await MovedAsync(staff.Administrator, id, Closed);

        Assert.Equal(
            "The appointment cannot move to Paid yet. The balance is not zero.",
            problem.GetProperty("detail").GetString());
        Assert.Equal(("Paid", "Closed", 0m), (paid.Status, closed.Status, closed.Balance));
    }

    // AC-3: every step goes through the API, from booking to closing.
    [Fact]
    public async Task Appointment_goes_from_Scheduled_to_Closed_with_a_payment_in_two_parts()
    {
        using var staff = await StaffAsync();
        var code = Guid.NewGuid().ToString("N")[..16];
        var serviceResponse = await staff.Administrator.PostAsJsonAsync(
            "/api/services", new ServiceRequest(code, $"Service {code}", "Examination", 30, 150.00m), Cancellation);
        var service = (await serviceResponse.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
        var pet = await api.CreatePetAsync();

        var booking = await staff.Administrator.PostAsJsonAsync(
            "/api/appointments",
            new BookAppointmentRequest(
                pet.Id, staff.VeterinarianId, Slot.ToString("O", CultureInfo.InvariantCulture), 30, "Limping"),
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        var booked = (await booking.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        var id = booked.Id;
        var checkedIn = await MovedAsync(staff.Administrator, id, CheckedIn);
        var inProgress = await MovedAsync(staff.AssignedVeterinarian, id, InProgress);
        await ChangedAsync(staff.AssignedVeterinarian.PostAsJsonAsync(
            $"/api/appointments/{id}/line-items", new AddLineItemRequest(service.Id, null, 1m), Cancellation));
        await ChangedAsync(staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record", new MedicalRecordRequest(null, null, null, "Otitis"), Cancellation));
        var ready = await MovedAsync(staff.AssignedVeterinarian, id, Ready);
        await PaidAsync(staff, id, 100.00m);
        await PaidAsync(staff, id, 50.00m);
        var paid = await MovedAsync(staff.Administrator, id, Paid);
        var closed = await MovedAsync(staff.Administrator, id, Closed);

        Assert.Equal(
            ["Scheduled", "CheckedIn", "InProgress", "Ready", "Paid", "Closed"],
            new[] { booked, checkedIn, inProgress, ready, paid, closed }.Select(step => step.Status));
        Assert.Equal((150.00m, 0m, 2), (closed.Total, closed.Balance, closed.Payments.Count));
    }

    // BR-11, A13
    [Theory]
    [MemberData(nameof(StatusesOtherThanReady))]
    public async Task Payment_in_another_status_returns_409_and_records_nothing(AppointmentStatus status)
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        await SetStatusAsync(id, status);

        var problem = await AssertRefusedAsync(
            staff, id, () => PayAsync(staff.Administrator, id, 1m), HttpStatusCode.Conflict);

        Assert.Equal(
            "Payments can be recorded only while the appointment is ready.", problem.GetProperty("detail").GetString());
        Assert.False((await GetAsync(staff.Administrator, id)).CanRecordPayment);
    }

    // BR-11, BR-10, A13
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.005")]
    [InlineData("10000000000")]
    [InlineData(null)]
    public async Task Invalid_amount_returns_400_naming_it_and_records_nothing(string? amount)
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        decimal? value = amount is null ? null : decimal.Parse(amount, CultureInfo.InvariantCulture);

        var problem = await AssertRefusedAsync(
            staff, id, () => PayAsync(staff.Administrator, id, value), HttpStatusCode.BadRequest);

        Assert.Equal("amount", Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_record_a_payment(Role? role, HttpStatusCode expected)
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        using var other = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();

        await AssertRefusedAsync(staff, id, () => PayAsync(other, id, 1m), expected);
        // Also the veterinarian to whom the appointment is assigned.
        await AssertRefusedAsync(
            staff, id, () => PayAsync(staff.AssignedVeterinarian, id, 1m), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Unknown_appointment_returns_404_and_no_route_changes_a_payment()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        var payment = Assert.Single((await PaidAsync(staff, id, 1m)).Payments);
        var path = $"/api/appointments/{id}/payments/{payment.Id}";

        Assert.Equal(
            HttpStatusCode.NotFound, (await PayAsync(staff.Administrator, Guid.NewGuid(), 1m)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await staff.Administrator.PutAsJsonAsync(path, new RecordPaymentRequest(2m), Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.Administrator.DeleteAsync(path, Cancellation)).StatusCode);
    }

    // BR-12: the items are 150.00 and 2 x 25.50, and 150.00 is paid.
    [Fact]
    public async Task After_R3_the_total_cannot_become_lower_than_the_amount_paid()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        await PaidAsync(staff, id, 150.00m);
        var rolledBack = await MovedAsync(staff.Administrator, id, InProgress, "Wrong dose");
        var examination = $"/api/appointments/{id}/line-items/{rolledBack.LineItems[0].Id}";
        var tablets = $"/api/appointments/{id}/line-items/{rolledBack.LineItems[1].Id}";

        // Without the examination the total is 51.00, and with 0.5 of it 126.00.
        var removing = await AssertRefusedAsync(
            staff, id, () => staff.AssignedVeterinarian.DeleteAsync(examination, Cancellation), HttpStatusCode.Conflict);
        await AssertRefusedAsync(
            staff,
            id,
            () => staff.AssignedVeterinarian.PutAsJsonAsync(examination, new ChangeLineItemRequest(0.5m), Cancellation),
            HttpStatusCode.Conflict);

        Assert.Equal(
            "The total cannot become lower than the amount already paid, 150.00.",
            removing.GetProperty("detail").GetString());

        // Lower, but still above the amount paid.
        var lower = await ChangedAsync(
            staff.AssignedVeterinarian.PutAsJsonAsync(tablets, new ChangeLineItemRequest(1m), Cancellation));
        Assert.Equal((175.50m, 25.50m), (lower.Total, lower.Balance));
        // Exactly the amount paid.
        var exact = await ChangedAsync(staff.AssignedVeterinarian.DeleteAsync(tablets, Cancellation));
        Assert.Equal((150.00m, 0m), (exact.Total, exact.Balance));
        var higher = await ChangedAsync(
            staff.AssignedVeterinarian.PutAsJsonAsync(examination, new ChangeLineItemRequest(2m), Cancellation));
        Assert.Equal((300.00m, 150.00m, 1), (higher.Total, higher.Balance, higher.Payments.Count));
    }

    // R4, then the whole way to Closed again.
    [Fact]
    public async Task R4_keeps_the_payments_so_that_nothing_more_can_be_paid()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        await PaidAsync(staff, id, 201m);
        await MovedAsync(staff.Administrator, id, Paid);
        var ready = await MovedAsync(staff.Administrator, id, Ready, "Check the items");

        await AssertRefusedAsync(staff, id, () => PayAsync(staff.Administrator, id, 0.01m), HttpStatusCode.Conflict);

        Assert.Equal((0m, 1, false), (ready.Balance, ready.Payments.Count, ready.CanRecordPayment));
    }

    // BR-11: both fit the balance of 201.00 on their own, and together they do not.
    [Fact]
    public async Task Two_parallel_payments_that_together_exceed_the_balance_record_only_one()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        var entriesBefore = (await AuditAsync(staff, id)).Count;

        var responses = await Task.WhenAll(
            PayAsync(staff.Administrator, id, 150m), PayAsync(staff.Administrator, id, 150m));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        var appointment = await GetAsync(staff.Administrator, id);
        Assert.Equal((51m, 1), (appointment.Balance, appointment.Payments.Count));
        Assert.Equal(entriesBefore + 1, (await AuditAsync(staff, id)).Count);
    }

    // The balance is read after the lock, so a payment in progress is counted.
    [Fact]
    public async Task Payment_waits_for_a_payment_in_progress_and_counts_it()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var other = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Appointments" WHERE "Id" = {id} FOR UPDATE""", Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "Payments" ("Id", "AppointmentId", "Amount", "Date", "RecordedById")
            SELECT {Guid.NewGuid()}, "Id", 150, now(), "AdministratorId" FROM "Appointments" WHERE "Id" = {id}
            """,
            Cancellation);

        var pending = PayAsync(staff.Administrator, id, 150m);
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await other.CommitAsync(Cancellation);
        Assert.Equal(HttpStatusCode.Conflict, (await pending).StatusCode);
        Assert.Single((await GetAsync(staff.Administrator, id)).Payments);
    }

    // BR-2
    [Fact]
    public async Task Payment_and_audit_entry_are_both_discarded_when_the_entry_cannot_be_saved()
    {
        using var staff = await StaffAsync();
        var id = await ReadyAsync(staff);
        var refuse =
            $"""
            CREATE OR REPLACE FUNCTION refuse_payment_audit_in_test() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Refused by the test.';
            END;
            $$;
            CREATE TRIGGER "TR_Test_RefusePaymentAudit" BEFORE INSERT ON "AuditEntries"
            FOR EACH ROW WHEN (NEW."AppointmentId" = '{id}') EXECUTE FUNCTION refuse_payment_audit_in_test();
            """;
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        await database.ExecuteSqlRawAsync(refuse, Cancellation);
        try
        {
            var response = await PayAsync(staff.Administrator, id, 1m);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Empty((await GetAsync(staff.Administrator, id)).Payments);
        }
        finally
        {
            await database.ExecuteSqlRawAsync(
                """DROP TRIGGER "TR_Test_RefusePaymentAudit" ON "AuditEntries";""", CancellationToken.None);
        }
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, Guid id, decimal? amount) =>
        client.PostAsJsonAsync($"/api/appointments/{id}/payments", new RecordPaymentRequest(amount), Cancellation);

    private static Task<AppointmentResponse> PaidAsync(Staff staff, Guid id, decimal amount) =>
        ChangedAsync(PayAsync(staff.Administrator, id, amount));

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client, Guid id, AppointmentStatus to, string? reason = null) =>
        client.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to.ToString(), reason), Cancellation);

    private static Task<AppointmentResponse> MovedAsync(
        HttpClient client, Guid id, AppointmentStatus to, string? reason = null) =>
        ChangedAsync(MoveAsync(client, id, to, reason));

    private static async Task<AppointmentResponse> ChangedAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
    }

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static async Task<List<AuditEntryResponse>> AuditAsync(Staff staff, Guid id) =>
        (await staff.Administrator.GetFromJsonAsync<List<AuditEntryResponse>>(
            $"/api/appointments/{id}/audit", Cancellation))!;

    /// <summary>Also asserts that the appointment, its payments and its audit log stay as they were.</summary>
    private static async Task<JsonElement> AssertRefusedAsync(
        Staff staff, Guid id, Func<Task<HttpResponseMessage>> request, HttpStatusCode expected)
    {
        var before = await GetAsync(staff.Administrator, id);
        var entries = await AuditAsync(staff, id);

        var response = await request();

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AppointmentAssert.Same(before, await GetAsync(staff.Administrator, id));
        Assert.Equal(entries, await AuditAsync(staff, id));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private async Task SetStatusAsync(Guid id, AppointmentStatus status)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.ExecuteSqlAsync(
            $"""UPDATE "Appointments" SET "Status" = {status.ToString()} WHERE "Id" = {id}""", Cancellation);
    }

    /// <summary>A ready appointment with one service of 150.00 and two of a medication at 25.50 (AC-7).</summary>
    private async Task<Guid> ReadyAsync(Staff staff)
    {
        var code = Guid.NewGuid().ToString("N")[..16];
        var serviceResponse = await staff.Administrator.PostAsJsonAsync(
            "/api/services", new ServiceRequest(code, $"Service {code}", "Examination", 30, 150.00m), Cancellation);
        var service = (await serviceResponse.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
        var medicationResponse = await staff.Administrator.PostAsJsonAsync(
            "/api/medications", new MedicationRequest(code, $"Medication {code}", "Tablet", 10m, 25.50m), Cancellation);
        var medication = (await medicationResponse.Content.ReadFromJsonAsync<MedicationResponse>(Cancellation))!;
        var id = await api.CreateAppointmentAsync(InProgress, staff.VeterinarianId, Slot);
        var path = $"/api/appointments/{id}/line-items";

        await ChangedAsync(staff.AssignedVeterinarian.PostAsJsonAsync(
            path, new AddLineItemRequest(service.Id, null, 1m), Cancellation));
        await ChangedAsync(staff.AssignedVeterinarian.PostAsJsonAsync(
            path, new AddLineItemRequest(null, medication.Id, 2m), Cancellation));
        await ChangedAsync(staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record", new MedicalRecordRequest(null, null, null, "Otitis"), Cancellation));
        await MovedAsync(staff.AssignedVeterinarian, id, Ready);
        return id;
    }

    private async Task<Staff> StaffAsync()
    {
        var user = await api.CreateUserAsync(Role.Veterinarian);
        var veterinarian = await fixedTime.CreateClientAsync(user.Email);
        var me = (await veterinarian.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        return new Staff(await fixedTime.CreateClientAsync(Role.Administrator), veterinarian, me.EmployeeId!.Value);
    }

    /// <summary>The seeded administrator and a new veterinarian, to whom the test assigns its appointment.</summary>
    private sealed record Staff(HttpClient Administrator, HttpClient AssignedVeterinarian, Guid VeterinarianId) : IDisposable
    {
        public void Dispose()
        {
            Administrator.Dispose();
            AssignedVeterinarian.Dispose();
        }
    }
}
