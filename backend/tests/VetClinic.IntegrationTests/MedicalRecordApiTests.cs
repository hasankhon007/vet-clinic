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

namespace VetClinic.IntegrationTests;

/// <summary>BR-6. Every test has its own veterinarian, so that the appointments of other tests cannot overlap.</summary>
public class MedicalRecordApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    private static readonly MedicalRecordRequest Record = new(4.25m, "Limps since Monday", "Swollen paw", "Sprain");

    public static TheoryData<AppointmentStatus> StatusesOtherThanInProgress =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.InProgress)];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Assigned_veterinarian_records_the_medical_fields_which_staff_can_read()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);
        var before = await GetAsync(assigned, id);

        var response = await SaveAsync(assigned, id, Record with { Diagnosis = " Sprain\nof the left paw " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        Assert.Equal((4.25m, "Limps since Monday", "Swollen paw", "Sprain\nof the left paw"), Fields(saved));
        AppointmentAssert.Same(saved, await GetAsync(assigned, id));
        Assert.Equal(Fields(saved), Fields(await GetAsync(admin, id)));
        // Nothing else changes.
        AppointmentAssert.Same(
            before,
            saved with { Weight = null, Anamnesis = null, ExaminationNotes = null, Diagnosis = null });
        // A4
        Assert.Empty((await admin.GetFromJsonAsync<List<AuditEntryResponse>>(
            $"/api/appointments/{id}/audit", Cancellation))!);
    }

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task List_leaves_out_the_medical_texts_that_the_single_appointment_has(Role role)
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        using var reader = await fixedTime.CreateClientAsync(role);
        var id = await RecordedAppointmentAsync(assigned, employeeId);

        // Read as JSON, because a response type would hide a field that it does not know.
        var list = await reader.GetFromJsonAsync<JsonElement>(
            $"/api/appointments?veterinarianId={employeeId}", Cancellation);

        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.Equal(4.25m, item.GetProperty("weight").GetDecimal());
        Assert.False(item.TryGetProperty("anamnesis", out _));
        Assert.False(item.TryGetProperty("examinationNotes", out _));
        Assert.False(item.TryGetProperty("diagnosis", out _));
        Assert.Equal((4.25m, "Limps since Monday", "Swollen paw", "Sprain"), Fields(await GetAsync(reader, id)));
    }

    [Fact]
    public async Task Missing_and_blank_fields_become_empty()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await RecordedAppointmentAsync(assigned, employeeId);

        var response = await assigned.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record", new { anamnesis = " ", diagnosis = "Otitis" }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((null, null, null, "Otitis"), Fields(await GetAsync(assigned, id)));
    }

    [Theory]
    [MemberData(nameof(StatusesOtherThanInProgress))]
    public async Task Saving_outside_InProgress_returns_409_and_changes_nothing(AppointmentStatus status)
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await api.CreateAppointmentAsync(status, employeeId, Slot);

        await AssertRefusedAsync(assigned, assigned, id, Record, HttpStatusCode.Conflict);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.Administrator, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Saving_by_anyone_but_the_assigned_veterinarian_is_refused_and_changes_nothing(
        Role? role, HttpStatusCode expected)
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        // The seeded veterinarian is not the assigned one.
        using var other = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();
        var id = await RecordedAppointmentAsync(assigned, employeeId);

        await AssertRefusedAsync(other, assigned, id, new MedicalRecordRequest(9m, "x", "x", "x"), expected);
    }

    // The access is checked before the status.
    [Fact]
    public async Task Another_veterinarian_gets_403_also_outside_InProgress()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        using var other = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.Closed, employeeId, Slot);

        await AssertRefusedAsync(other, assigned, id, Record, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("4.2501")]
    [InlineData("100000")]
    public async Task Invalid_weight_returns_400_naming_it_and_changes_nothing(string weight)
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await RecordedAppointmentAsync(assigned, employeeId);
        var invalid = Record with
        {
            Weight = decimal.Parse(weight, CultureInfo.InvariantCulture),
            Diagnosis = "Changed",
        };

        var problem = await AssertRefusedAsync(assigned, assigned, id, invalid, HttpStatusCode.BadRequest);

        Assert.Equal("weight", Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("99999.999")]
    public async Task Smallest_and_largest_weight_are_stored_exactly(string weight)
    {
        var kilograms = decimal.Parse(weight, CultureInfo.InvariantCulture);
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);

        var response = await SaveAsync(assigned, id, Record with { Weight = kilograms });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(kilograms, (await GetAsync(assigned, id)).Weight);
    }

    [Fact]
    public async Task Text_is_accepted_up_to_10000_characters_and_longer_ones_are_all_named()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);
        var longest = new string('a', 10_000);
        var tooLong = longest + "a";

        var accepted = await SaveAsync(assigned, id, new(null, longest, longest, longest));
        var problem = await AssertRefusedAsync(
            assigned, assigned, id, new(null, tooLong, tooLong, tooLong), HttpStatusCode.BadRequest);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(
            ["anamnesis", "diagnosis", "examinationNotes"],
            problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Unknown_appointment_returns_404()
    {
        using var vet = await fixedTime.CreateClientAsync(Role.Veterinarian);

        var response = await SaveAsync(vet, Guid.NewGuid(), Record);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // The UI shows the form only when this says so.
    [Theory]
    [InlineData(AppointmentStatus.InProgress, true)]
    [InlineData(AppointmentStatus.OnHold, false)]
    [InlineData(AppointmentStatus.Closed, false)]
    public async Task Response_says_whether_its_reader_can_edit_the_medical_record(
        AppointmentStatus status, bool expectedForAssigned)
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        using var other = await fixedTime.CreateClientAsync(Role.Veterinarian);
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var id = await api.CreateAppointmentAsync(status, employeeId, Slot);

        Assert.Equal(expectedForAssigned, (await GetAsync(assigned, id)).CanEditMedicalRecord);
        Assert.False((await GetAsync(other, id)).CanEditMedicalRecord);
        Assert.False((await GetAsync(admin, id)).CanEditMedicalRecord);
    }

    // A booking holds the row of the veterinarian. Going on without it could end in a deadlock on the overlap rule.
    [Fact]
    public async Task Saving_waits_for_a_booking_of_the_same_veterinarian_in_progress()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);

        var response = await SaveDuringAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {employeeId} FOR UPDATE""", assigned, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Saving_during_a_transition_out_of_InProgress_returns_409_and_changes_nothing()
    {
        var (veterinarian, employeeId) = await VeterinarianAsync();
        using var assigned = veterinarian;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);

        var response = await SaveDuringAsync(
            $"""UPDATE "Appointments" SET "Status" = 'OnHold' WHERE "Id" = {id}""", assigned, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal((null, null, null, null), Fields(await GetAsync(assigned, id)));
    }

    /// <summary>Saves while another transaction has run the statement, and commits that one once the save waits for it.</summary>
    private async Task<HttpResponseMessage> SaveDuringAsync(FormattableString statement, HttpClient client, Guid id)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var other = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(statement, Cancellation);

        var pending = SaveAsync(client, id, Record);
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await other.CommitAsync(Cancellation);
        return await pending;
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid id, MedicalRecordRequest request) =>
        client.PutAsJsonAsync($"/api/appointments/{id}/medical-record", request, Cancellation);

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static (decimal?, string?, string?, string?) Fields(AppointmentResponse appointment) =>
        (appointment.Weight, appointment.Anamnesis, appointment.ExaminationNotes, appointment.Diagnosis);

    private static async Task<JsonElement> AssertRefusedAsync(
        HttpClient client, HttpClient reader, Guid id, MedicalRecordRequest request, HttpStatusCode expected)
    {
        var before = await GetAsync(reader, id);

        var response = await SaveAsync(client, id, request);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AppointmentAssert.Same(before, await GetAsync(reader, id));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    private async Task<Guid> RecordedAppointmentAsync(HttpClient assigned, Guid employeeId)
    {
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, employeeId, Slot);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(assigned, id, Record)).StatusCode);
        return id;
    }

    /// <summary>A new veterinarian, signed in, with the employee ID.</summary>
    private async Task<(HttpClient Client, Guid EmployeeId)> VeterinarianAsync()
    {
        var user = await api.CreateUserAsync(Role.Veterinarian);
        var client = await fixedTime.CreateClientAsync(user.Email);
        var me = (await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        return (client, me.EmployeeId!.Value);
    }
}
