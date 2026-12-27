using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

/// <summary>Prescriptions. Every test has its own veterinarian and medications.</summary>
public class PrescriptionApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    public static TheoryData<AppointmentStatus> StatusesOtherThanInProgress =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.InProgress)];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // BR-6, A11
    [Fact]
    public async Task Assigned_veterinarian_adds_changes_and_removes_prescriptions_which_staff_can_read()
    {
        using var staff = await StaffAsync();
        var first = await MedicationAsync(staff, 1m, 10m);
        var second = await MedicationAsync(staff, 1m, 20m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);

        await AddedAsync(staff, id, new(first.Id, " 1 tablet ", "twice a day", 5));
        var added = await AddedAsync(staff, id, new(second.Id, "2 ml", "daily", 1));

        Assert.Equal(
            [(first.Id, first.Name, "Tablet", "1 tablet", "twice a day", 5), (second.Id, second.Name, "Tablet", "2 ml", "daily", 1)],
            added.Prescriptions.Select(Shown));
        Assert.Equal((0m, 0), (added.Total, added.LineItems.Count));
        AppointmentAssert.Same(added, await GetAsync(staff.AssignedVeterinarian, id));
        Assert.Equal(added.Prescriptions, (await GetAsync(staff.Administrator, id)).Prescriptions);

        var path = $"/api/appointments/{id}/prescriptions/{added.Prescriptions[0].Id}";
        var changed = await staff.AssignedVeterinarian.PutAsJsonAsync(
            path, new ChangePrescriptionRequest("half a tablet", "daily", 10), Cancellation);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var afterChange = await GetAsync(staff.Administrator, id);
        Assert.Equal(
            (first.Id, first.Name, "Tablet", "half a tablet", "daily", 10), Shown(afterChange.Prescriptions[0]));
        Assert.Equal(added.Prescriptions[1], afterChange.Prescriptions[1]);

        var removed = await staff.AssignedVeterinarian.DeleteAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(added.Prescriptions[1], Assert.Single((await GetAsync(staff.Administrator, id)).Prescriptions));
        // A4: prescription changes are not audited.
        Assert.Empty(await AuditAsync(staff, id));
    }

    // BR-6
    [Theory]
    [MemberData(nameof(StatusesOtherThanInProgress))]
    public async Task Changes_outside_InProgress_return_409_and_change_nothing(AppointmentStatus status)
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        await SetStatusAsync(id, status);

        foreach (var request in Changes(staff.AssignedVeterinarian, id, prescriptionId, medicationId))
        {
            var problem = await AssertRefusedAsync(staff, id, request, HttpStatusCode.Conflict);

            Assert.Equal(
                "Prescriptions can be changed only while the appointment is in progress.",
                problem.GetProperty("detail").GetString());
        }
    }

    // BR-6, BR-18. The signed-in veterinarian is not the assigned one.
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.Administrator, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Changes_by_anyone_but_the_assigned_veterinarian_are_refused_and_change_nothing(
        Role? role, HttpStatusCode expected)
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        using var other = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();

        foreach (var request in Changes(other, id, prescriptionId, medicationId))
        {
            var problem = await AssertRefusedAsync(staff, id, request, expected);

            if (role == Role.Veterinarian)
            {
                Assert.Equal(
                    "Only the assigned veterinarian may change prescriptions.",
                    problem.GetProperty("detail").GetString());
            }
        }
    }

    // BR-17
    [Fact]
    public async Task Inactive_medication_returns_409_and_adds_nothing()
    {
        using var staff = await StaffAsync();
        var medication = await MedicationAsync(staff, 1m, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await DeactivateAsync(staff, medication.Id);

        var problem = await AssertRefusedAsync(
            staff,
            id,
            () => AddAsync(staff.AssignedVeterinarian, id, new(medication.Id, "1 tablet", "daily", 5)),
            HttpStatusCode.Conflict);

        Assert.Equal(
            "The medication is deactivated and cannot be prescribed.", problem.GetProperty("detail").GetString());
    }

    // A20, BR-17
    [Fact]
    public async Task Update_that_names_another_inactive_medication_keeps_the_medication()
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        var other = await MedicationAsync(staff, 1m, 10m);
        await DeactivateAsync(staff, other.Id);

        var response = await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/prescriptions/{prescriptionId}",
            new { medicationId = other.Id, dosage = "3 ml", frequency = "daily", durationDays = 2 },
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prescription = Assert.Single((await GetAsync(staff.Administrator, id)).Prescriptions);
        Assert.Equal((medicationId, "3 ml"), (prescription.MedicationId, prescription.Dosage));
    }

    // A20, BR-17
    [Fact]
    public async Task Prescription_of_a_medication_deactivated_later_can_still_be_updated()
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        await DeactivateAsync(staff, medicationId);

        var response = await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/prescriptions/{prescriptionId}",
            new ChangePrescriptionRequest("3 tablets", "daily", 5),
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("3 tablets", Assert.Single((await GetAsync(staff.Administrator, id)).Prescriptions).Dosage);
    }

    // BR-22
    [Fact]
    public async Task Later_medication_changes_do_not_affect_existing_prescriptions()
    {
        using var staff = await StaffAsync();
        var medication = await MedicationAsync(staff, 1m, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var existing = Assert.Single(
            (await AddedAsync(staff, id, new(medication.Id, "1 tablet", "daily", 5))).Prescriptions);
        var newName = $"Renamed {medication.Sku}";
        (await staff.Administrator.PutAsJsonAsync(
            $"/api/medications/{medication.Id}",
            new MedicationRequest(medication.Sku, newName, "Syrup", 1m, 10m),
            Cancellation)).EnsureSuccessStatusCode();

        (await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/prescriptions/{existing.Id}",
            new ChangePrescriptionRequest("2 ml", "weekly", 7),
            Cancellation)).EnsureSuccessStatusCode();
        var added = await AddedAsync(staff, id, new(medication.Id, "3 ml", "daily", 1));

        Assert.Equal(
            [(medication.Id, medication.Name, "Tablet", "2 ml", "weekly", 7), (medication.Id, newName, "Syrup", "3 ml", "daily", 1)],
            added.Prescriptions.Select(Shown));
    }

    [Theory]
    [InlineData(null, "daily", 5, "dosage")]
    [InlineData("  ", "daily", 5, "dosage")]
    [InlineData("1 tablet", null, 5, "frequency")]
    [InlineData("1 tablet", "daily", null, "durationDays")]
    [InlineData("1 tablet", "daily", 0, "durationDays")]
    [InlineData("1 tablet", "daily", -1, "durationDays")]
    public async Task Missing_or_invalid_field_returns_400_naming_it_when_adding_and_changing(
        string? dosage, string? frequency, int? durationDays, string field)
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        var path = $"/api/appointments/{id}/prescriptions";

        await AssertInvalidAsync(
            staff, id, () => AddAsync(staff.AssignedVeterinarian, id, new(medicationId, dosage, frequency, durationDays)), field);
        await AssertInvalidAsync(
            staff,
            id,
            () => staff.AssignedVeterinarian.PutAsJsonAsync(
                $"{path}/{prescriptionId}", new ChangePrescriptionRequest(dosage, frequency, durationDays), Cancellation),
            field);
    }

    [Theory]
    [InlineData(Prescription.MaxDosageLength, Prescription.MaxFrequencyLength, null)]
    [InlineData(Prescription.MaxDosageLength + 1, 1, "dosage")]
    [InlineData(1, Prescription.MaxFrequencyLength + 1, "frequency")]
    public async Task Texts_up_to_the_longest_allowed_are_stored(int dosageLength, int frequencyLength, string? field)
    {
        using var staff = await StaffAsync();
        var medication = await MedicationAsync(staff, 1m, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var request = new AddPrescriptionRequest(
            medication.Id, new string('a', dosageLength), new string('b', frequencyLength), 1);

        if (field is null)
        {
            var prescription = Assert.Single((await AddedAsync(staff, id, request)).Prescriptions);
            Assert.Equal((request.Dosage, request.Frequency), (prescription.Dosage, prescription.Frequency));
        }
        else
        {
            await AssertInvalidAsync(staff, id, () => AddAsync(staff.AssignedVeterinarian, id, request), field);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_or_unknown_medication_returns_400_naming_it(bool unknown)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var request = new AddPrescriptionRequest(unknown ? Guid.NewGuid() : null, "1 tablet", "daily", 5);

        await AssertInvalidAsync(staff, id, () => AddAsync(staff.AssignedVeterinarian, id, request), "medicationId");
    }

    [Fact]
    public async Task Unknown_appointment_or_prescription_and_one_of_another_appointment_return_404()
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, medicationId) = await AppointmentWithPrescriptionAsync(staff);
        var other = await api.CreateAppointmentAsync(
            AppointmentStatus.InProgress, staff.VeterinarianId, Slot.AddHours(2));

        foreach (var request in Changes(staff.AssignedVeterinarian, Guid.NewGuid(), prescriptionId, medicationId))
        {
            Assert.Equal(HttpStatusCode.NotFound, (await request()).StatusCode);
        }

        // Adding, the first of the three, names no existing prescription.
        foreach (var request in Changes(staff.AssignedVeterinarian, other, prescriptionId, medicationId).Skip(1))
        {
            await AssertRefusedAsync(staff, id, request, HttpStatusCode.NotFound);
        }
    }

    // R2, AC-4
    [Fact]
    public async Task R2_returns_409_while_a_prescription_exists_and_succeeds_once_it_is_removed()
    {
        using var staff = await StaffAsync();
        var (id, prescriptionId, _) = await AppointmentWithPrescriptionAsync(staff);

        var problem = await AssertRefusedAsync(staff, id, () => RollBackAsync(staff, id), HttpStatusCode.Conflict);
        (await staff.AssignedVeterinarian.DeleteAsync(
            $"/api/appointments/{id}/prescriptions/{prescriptionId}", Cancellation)).EnsureSuccessStatusCode();
        var response = await RollBackAsync(staff, id);

        Assert.Equal(
            "The appointment cannot move to CheckedIn yet. Prescriptions must be removed first.",
            problem.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CheckedIn", (await GetAsync(staff.Administrator, id)).Status);
    }

    [Fact]
    public async Task Database_refuses_a_course_of_no_days()
    {
        using var staff = await StaffAsync();
        var (_, prescriptionId, _) = await AppointmentWithPrescriptionAsync(staff);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        var exception = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteSqlAsync(
            $"""UPDATE "Prescriptions" SET "DurationDays" = 0 WHERE "Id" = {prescriptionId}""", Cancellation));

        Assert.Equal("CK_Prescriptions_DurationDays", exception.ConstraintName);
    }

    // The status is checked after the lock, so a change cannot slip in next to a transition.
    [Fact]
    public async Task Adding_during_a_transition_out_of_InProgress_returns_409_and_adds_nothing()
    {
        using var staff = await StaffAsync();
        var medication = await MedicationAsync(staff, 1m, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transition = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""UPDATE "Appointments" SET "Status" = 'OnHold' WHERE "Id" = {id}""", Cancellation);

        var pending = AddAsync(staff.AssignedVeterinarian, id, new(medication.Id, "1 tablet", "daily", 5));
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await transition.CommitAsync(Cancellation);
        Assert.Equal(HttpStatusCode.Conflict, (await pending).StatusCode);
        Assert.Empty((await GetAsync(staff.Administrator, id)).Prescriptions);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    private static (Guid, string, string, string, string, int) Shown(PrescriptionResponse prescription) => (
        prescription.MedicationId,
        prescription.MedicationName,
        prescription.DosageForm,
        prescription.Dosage,
        prescription.Frequency,
        prescription.DurationDays);

    /// <summary>Adding, changing and removing.</summary>
    private static Func<Task<HttpResponseMessage>>[] Changes(
        HttpClient client, Guid id, Guid prescriptionId, Guid medicationId)
    {
        var path = $"/api/appointments/{id}/prescriptions";
        return
        [
            () => AddAsync(client, id, new(medicationId, "1 tablet", "daily", 5)),
            () => client.PutAsJsonAsync(
                $"{path}/{prescriptionId}", new ChangePrescriptionRequest("9 ml", "daily", 9), Cancellation),
            () => client.DeleteAsync($"{path}/{prescriptionId}", Cancellation),
        ];
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid id, AddPrescriptionRequest request) =>
        client.PostAsJsonAsync($"/api/appointments/{id}/prescriptions", request, Cancellation);

    private static Task<HttpResponseMessage> RollBackAsync(Staff staff, Guid id) =>
        staff.Administrator.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions",
            new TransitionRequest(nameof(AppointmentStatus.CheckedIn), "Wrong pet"),
            Cancellation);

    private static async Task<AppointmentResponse> AddedAsync(Staff staff, Guid id, AddPrescriptionRequest request)
    {
        var response = await AddAsync(staff.AssignedVeterinarian, id, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
    }

    private static async Task DeactivateAsync(Staff staff, Guid medicationId) =>
        (await staff.Administrator.PostAsync($"/api/medications/{medicationId}/deactivate", null, Cancellation))
            .EnsureSuccessStatusCode();

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static async Task<List<AuditEntryResponse>> AuditAsync(Staff staff, Guid id) =>
        (await staff.Administrator.GetFromJsonAsync<List<AuditEntryResponse>>(
            $"/api/appointments/{id}/audit", Cancellation))!;

    /// <summary>Also asserts that the appointment, its prescriptions and its audit log stay as they were.</summary>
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

    private static async Task AssertInvalidAsync(
        Staff staff, Guid id, Func<Task<HttpResponseMessage>> request, string field)
    {
        var problem = await AssertRefusedAsync(staff, id, request, HttpStatusCode.BadRequest);

        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    private async Task<(Guid AppointmentId, Guid PrescriptionId, Guid MedicationId)> AppointmentWithPrescriptionAsync(
        Staff staff)
    {
        var medication = await MedicationAsync(staff, 1m, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var appointment = await AddedAsync(staff, id, new(medication.Id, "1 tablet", "daily", 5));
        return (id, Assert.Single(appointment.Prescriptions).Id, medication.Id);
    }

    private static async Task<MedicationResponse> MedicationAsync(Staff staff, decimal purchasePrice, decimal salePrice)
    {
        var sku = Guid.NewGuid().ToString("N")[..16];
        var response = await staff.Administrator.PostAsJsonAsync(
            "/api/medications",
            new MedicationRequest(sku, $"Medication {sku}", "Tablet", purchasePrice, salePrice),
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MedicationResponse>(Cancellation))!;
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
