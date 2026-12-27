using System.Globalization;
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

/// <summary>Line items and the total. Every test has its own veterinarian and price list items.</summary>
public class LineItemApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    public static TheoryData<AppointmentStatus> StatusesOtherThanInProgress =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.InProgress)];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // AC-7, BR-8
    [Fact]
    public async Task Items_of_150_00_and_twice_25_50_give_a_total_of_201_00_which_staff_can_read()
    {
        using var staff = await StaffAsync();
        var examination = await ServiceAsync(staff, 150.00m);
        var tablets = await MedicationAsync(staff, purchasePrice: 11m, salePrice: 25.50m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);

        await AddedAsync(staff, id, new(examination.Id, null, 1m));
        var appointment = await AddedAsync(staff, id, new(null, tablets.Id, 2m));

        Assert.Equal(201.00m, appointment.Total);
        Assert.Equal(
            [(examination.Name, 1m, 150.00m, 150.00m), (tablets.Name, 2m, 25.50m, 51.00m)],
            appointment.LineItems.Select(item => (item.Name, item.Quantity, item.UnitPrice, item.Amount)));
        AppointmentAssert.Same(appointment, await GetAsync(staff.AssignedVeterinarian, id));
        var read = await GetAsync(staff.Administrator, id);
        Assert.Equal((201.00m, 2), (read.Total, read.LineItems.Count));
    }

    // A10
    [Fact]
    public async Task Medication_is_charged_at_the_sale_price_and_the_assigned_veterinarian_performs_both_kinds()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 40m);
        var medication = await MedicationAsync(staff, purchasePrice: 7.10m, salePrice: 12.40m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);

        await AddedAsync(staff, id, new(service.Id, null, 1m));
        var items = (await AddedAsync(staff, id, new(null, medication.Id, 1m))).LineItems;

        Assert.Equal(
            (service.Id, null, service.Code, 40m),
            (items[0].ServiceId, items[0].MedicationId, items[0].Code, items[0].UnitPrice));
        Assert.Equal(
            (null, medication.Id, medication.Sku, 12.40m),
            (items[1].ServiceId, items[1].MedicationId, items[1].Code, items[1].UnitPrice));
        Assert.All(items, item => Assert.Equal(
            (staff.VeterinarianId, "Test Employee"), (item.PerformerId, item.PerformerName)));
    }

    // AC-8, BR-9
    [Fact]
    public async Task Changing_the_price_list_leaves_unit_prices_and_total_unchanged()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 150m);
        var medication = await MedicationAsync(staff, 10m, 25.50m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await AddedAsync(staff, id, new(service.Id, null, 1m));
        var before = await AddedAsync(staff, id, new(null, medication.Id, 2m));

        (await staff.Administrator.PutAsJsonAsync(
            $"/api/services/{service.Id}",
            new ServiceRequest(service.Code, service.Name, service.Category, 30, 999m),
            Cancellation)).EnsureSuccessStatusCode();
        (await staff.Administrator.PutAsJsonAsync(
            $"/api/medications/{medication.Id}",
            new MedicationRequest(medication.Sku, medication.Name, medication.DosageForm, 10m, 888m),
            Cancellation)).EnsureSuccessStatusCode();

        var after = await GetAsync(staff.Administrator, id);
        Assert.Equal((201m, 201m), (before.Total, after.Total));
        Assert.Equal([150m, 25.50m], after.LineItems.Select(item => item.UnitPrice));
    }

    // BR-9, BR-2
    [Fact]
    public async Task Renaming_in_the_price_list_leaves_the_names_of_added_items_and_their_audit_texts_unchanged()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 150m);
        var medication = await MedicationAsync(staff, 10m, 25.50m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await AddedAsync(staff, id, new(service.Id, null, 1m));
        var items = (await AddedAsync(staff, id, new(null, medication.Id, 2m))).LineItems;

        (await staff.Administrator.PutAsJsonAsync(
            $"/api/services/{service.Id}",
            new ServiceRequest(service.Code, $"Renamed {service.Code}", service.Category, 30, 150m),
            Cancellation)).EnsureSuccessStatusCode();
        (await staff.Administrator.PutAsJsonAsync(
            $"/api/medications/{medication.Id}",
            new MedicationRequest(medication.Sku, $"Renamed {medication.Sku}", medication.DosageForm, 10m, 25.50m),
            Cancellation)).EnsureSuccessStatusCode();
        var afterRename = await GetAsync(staff.Administrator, id);
        (await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/line-items/{items[0].Id}", new ChangeLineItemRequest(2m), Cancellation))
            .EnsureSuccessStatusCode();
        (await staff.AssignedVeterinarian.DeleteAsync(
            $"/api/appointments/{id}/line-items/{items[1].Id}", Cancellation)).EnsureSuccessStatusCode();

        Assert.Equal([service.Name, medication.Name], afterRename.LineItems.Select(item => item.Name));
        Assert.Equal(
            [
                ($"{service.Name}: 1 x 150.00", $"{service.Name}: 2 x 150.00"),
                ($"{medication.Name}: 2 x 25.50", null),
            ],
            (await AuditAsync(staff, id)).Skip(2).Select(entry => (entry.OldValue!, entry.NewValue)));
    }

    // BR-10
    [Theory]
    [InlineData("1.50", "10.00", "15.00")]
    [InlineData("0.50", "0.25", "0.13")]
    [InlineData("0.50", "25.55", "12.78")]
    public async Task Line_amount_is_rounded_half_up(string quantity, string price, string amount)
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, Number(price));
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);

        var appointment = await AddedAsync(staff, id, new(service.Id, null, Number(quantity)));

        var item = Assert.Single(appointment.LineItems);
        Assert.Equal((Number(quantity), Number(amount), Number(amount)), (item.Quantity, item.Amount, appointment.Total));
    }

    // BR-10: the sum of 0.125 and 0.125 would be 0.25.
    [Fact]
    public async Task Total_adds_amounts_that_are_rounded_per_line()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 0.25m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);

        await AddedAsync(staff, id, new(service.Id, null, 0.50m));
        var appointment = await AddedAsync(staff, id, new(service.Id, null, 0.50m));

        Assert.Equal(0.26m, appointment.Total);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.005")]
    [InlineData("10000000000")]
    [InlineData(null)]
    public async Task Invalid_quantity_returns_400_naming_it_when_adding_and_changing(string? quantity)
    {
        using var staff = await StaffAsync();
        var (id, lineItemId, serviceId) = await AppointmentWithItemAsync(staff);
        decimal? value = quantity is null ? null : Number(quantity);
        var path = $"/api/appointments/{id}/line-items";

        foreach (var request in new Func<Task<HttpResponseMessage>>[]
        {
            () => staff.AssignedVeterinarian.PostAsJsonAsync(
                path, new AddLineItemRequest(serviceId, null, value), Cancellation),
            () => staff.AssignedVeterinarian.PutAsJsonAsync(
                $"{path}/{lineItemId}", new ChangeLineItemRequest(value), Cancellation),
        })
        {
            var problem = await AssertRefusedAsync(staff, id, request, HttpStatusCode.BadRequest);

            Assert.Equal("quantity", Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
        }
    }

    [Theory]
    [InlineData(false, false, "serviceId")]
    [InlineData(true, true, "serviceId")]
    [InlineData(true, false, "serviceId")]
    [InlineData(false, true, "medicationId")]
    public async Task Missing_double_or_unknown_item_returns_400(bool hasService, bool hasMedication, string field)
    {
        using var staff = await StaffAsync();
        var (id, _, _) = await AppointmentWithItemAsync(staff);
        var request = new AddLineItemRequest(
            hasService ? Guid.NewGuid() : null, hasMedication ? Guid.NewGuid() : null, 1m);

        var problem = await AssertRefusedAsync(
            staff, id, () => AddAsync(staff.AssignedVeterinarian, id, request), HttpStatusCode.BadRequest);

        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    // BR-17, A12
    [Theory]
    [InlineData("services")]
    [InlineData("medications")]
    public async Task Inactive_item_returns_409_when_added_while_the_quantity_of_an_added_one_can_change(string list)
    {
        using var staff = await StaffAsync();
        var isService = list == "services";
        var itemId = isService
            ? (await ServiceAsync(staff, 10m)).Id
            : (await MedicationAsync(staff, 1m, 10m)).Id;
        var request = new AddLineItemRequest(isService ? itemId : null, isService ? null : itemId, 1m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var added = Assert.Single((await AddedAsync(staff, id, request)).LineItems);
        (await staff.Administrator.PostAsync($"/api/{list}/{itemId}/deactivate", null, Cancellation))
            .EnsureSuccessStatusCode();

        await AssertRefusedAsync(
            staff, id, () => AddAsync(staff.AssignedVeterinarian, id, request), HttpStatusCode.Conflict);
        var changed = await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/line-items/{added.Id}", new ChangeLineItemRequest(3m), Cancellation);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(30m, (await GetAsync(staff.Administrator, id)).Total);
    }

    // BR-2
    [Fact]
    public async Task Adding_changing_and_removing_are_each_recorded_with_old_and_new_value()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 150m);
        var me = (await staff.AssignedVeterinarian.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var item = Assert.Single((await AddedAsync(staff, id, new(service.Id, null, 1m))).LineItems);
        var path = $"/api/appointments/{id}/line-items/{item.Id}";

        var changed = await staff.AssignedVeterinarian.PutAsJsonAsync(path, new ChangeLineItemRequest(1.5m), Cancellation);
        // The same quantity again changes nothing, so it adds no entry.
        var repeated = await staff.AssignedVeterinarian.PutAsJsonAsync(path, new ChangeLineItemRequest(1.50m), Cancellation);
        var removed = await staff.AssignedVeterinarian.DeleteAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(225m, (await changed.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!.Total);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        var afterRemoval = (await removed.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        Assert.Equal((0m, 0), (afterRemoval.Total, afterRemoval.LineItems.Count));
        var one = $"{service.Name}: 1 x 150.00";
        var more = $"{service.Name}: 1.5 x 150.00";
        var entries = await AuditAsync(staff, id);
        Assert.Equal(
            [("LineItemAdded", null, one), ("LineItemQuantityChanged", one, more), ("LineItemRemoved", more, null)],
            entries.Select(entry => (entry.Action, entry.OldValue, entry.NewValue)));
        Assert.All(entries, entry => Assert.Equal(
            (me.Id, FixedTimeApi.Now, null), (entry.UserId, entry.Time, entry.Reason)));
    }

    // BR-6
    [Theory]
    [MemberData(nameof(StatusesOtherThanInProgress))]
    public async Task Changes_outside_InProgress_return_409_and_change_nothing(AppointmentStatus status)
    {
        using var staff = await StaffAsync();
        var (id, lineItemId, serviceId) = await AppointmentWithItemAsync(staff);
        await SetStatusAsync(id, status);

        foreach (var request in Changes(staff.AssignedVeterinarian, id, lineItemId, serviceId))
        {
            var problem = await AssertRefusedAsync(staff, id, request, HttpStatusCode.Conflict);

            Assert.Equal(
                "Services and medications can be changed only while the appointment is in progress.",
                problem.GetProperty("detail").GetString());
        }
    }

    // BR-6, BR-18. The seeded veterinarian is not the assigned one.
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.Administrator, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Changes_by_anyone_but_the_assigned_veterinarian_are_refused_and_change_nothing(
        Role? role, HttpStatusCode expected)
    {
        using var staff = await StaffAsync();
        var (id, lineItemId, serviceId) = await AppointmentWithItemAsync(staff);
        using var other = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();

        foreach (var request in Changes(other, id, lineItemId, serviceId))
        {
            var problem = await AssertRefusedAsync(staff, id, request, expected);

            // The other roles are refused by the endpoint policy, before the appointment is looked at.
            if (role == Role.Veterinarian)
            {
                Assert.Equal(
                    "Only the assigned veterinarian may change services and medications.",
                    problem.GetProperty("detail").GetString());
            }
        }
    }

    [Fact]
    public async Task Unknown_appointment_or_item_and_an_item_of_another_appointment_return_404()
    {
        using var staff = await StaffAsync();
        var (id, lineItemId, serviceId) = await AppointmentWithItemAsync(staff);
        var other = await api.CreateAppointmentAsync(
            AppointmentStatus.InProgress, staff.VeterinarianId, Slot.AddHours(2));

        foreach (var request in Changes(staff.AssignedVeterinarian, Guid.NewGuid(), lineItemId, serviceId))
        {
            Assert.Equal(HttpStatusCode.NotFound, (await request()).StatusCode);
        }

        // Adding, the first of the three, names no existing item.
        foreach (var request in Changes(staff.AssignedVeterinarian, other, lineItemId, serviceId).Skip(1))
        {
            await AssertRefusedAsync(staff, id, request, HttpStatusCode.NotFound);
        }
    }

    // T3
    [Fact]
    public async Task T3_succeeds_with_a_diagnosis_and_one_line_item_and_is_recorded()
    {
        using var staff = await StaffAsync();
        var (id, _, _) = await AppointmentWithItemAsync(staff);
        (await staff.AssignedVeterinarian.PutAsJsonAsync(
            $"/api/appointments/{id}/medical-record", new MedicalRecordRequest(null, null, null, "Otitis"), Cancellation))
            .EnsureSuccessStatusCode();

        var response = await MoveAsync(staff.AssignedVeterinarian, id, AppointmentStatus.Ready, reason: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ready", (await GetAsync(staff.Administrator, id)).Status);
        var entry = (await AuditAsync(staff, id))[^1];
        Assert.Equal(("StatusChanged", "InProgress", "Ready"), (entry.Action, entry.OldValue, entry.NewValue));
    }

    // R2
    [Fact]
    public async Task R2_returns_409_while_a_line_item_exists_and_succeeds_once_it_is_removed()
    {
        using var staff = await StaffAsync();
        var (id, lineItemId, _) = await AppointmentWithItemAsync(staff);

        var problem = await AssertRefusedAsync(
            staff,
            id,
            () => MoveAsync(staff.Administrator, id, AppointmentStatus.CheckedIn, "Wrong pet"),
            HttpStatusCode.Conflict);
        (await staff.AssignedVeterinarian.DeleteAsync($"/api/appointments/{id}/line-items/{lineItemId}", Cancellation))
            .EnsureSuccessStatusCode();
        var response = await MoveAsync(staff.Administrator, id, AppointmentStatus.CheckedIn, "Wrong pet");

        Assert.Equal(
            "The appointment cannot move to CheckedIn yet. Line items must be removed first.",
            problem.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // BR-2
    [Fact]
    public async Task Item_and_audit_entry_are_both_discarded_when_the_entry_cannot_be_saved()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var refuse =
            $"""
            CREATE OR REPLACE FUNCTION refuse_line_item_audit_in_test() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Refused by the test.';
            END;
            $$;
            CREATE TRIGGER "TR_Test_RefuseLineItemAudit" BEFORE INSERT ON "AuditEntries"
            FOR EACH ROW WHEN (NEW."AppointmentId" = '{id}') EXECUTE FUNCTION refuse_line_item_audit_in_test();
            """;
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        await database.ExecuteSqlRawAsync(refuse, Cancellation);
        try
        {
            var response = await AddAsync(staff.AssignedVeterinarian, id, new(service.Id, null, 1m));

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Empty((await GetAsync(staff.Administrator, id)).LineItems);
        }
        finally
        {
            await database.ExecuteSqlRawAsync(
                """DROP TRIGGER "TR_Test_RefuseLineItemAudit" ON "AuditEntries";""", CancellationToken.None);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Database_accepts_exactly_one_of_service_and_medication(bool hasService, bool hasMedication)
    {
        using var staff = await StaffAsync();
        Guid? serviceId = hasService ? (await ServiceAsync(staff, 1m)).Id : null;
        Guid? medicationId = hasMedication ? (await MedicationAsync(staff, 1m, 1m)).Id : null;
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        var exception = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteSqlAsync(
            $"""
            INSERT INTO "LineItems" ("Id", "AppointmentId", "ServiceId", "MedicationId", "Name", "Quantity", "UnitPrice", "PerformerId")
            VALUES ({Guid.NewGuid()}, {id}, {serviceId}::uuid, {medicationId}::uuid, 'Item', 1, 1, {staff.VeterinarianId})
            """,
            Cancellation));

        Assert.Equal("CK_LineItems_ServiceOrMedication", exception.ConstraintName);
    }

    // The status is checked after the lock, so a change cannot slip in next to a transition.
    [Fact]
    public async Task Adding_during_a_transition_out_of_InProgress_returns_409_and_adds_nothing()
    {
        using var staff = await StaffAsync();
        var service = await ServiceAsync(staff, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transition = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""UPDATE "Appointments" SET "Status" = 'OnHold' WHERE "Id" = {id}""", Cancellation);

        var pending = AddAsync(staff.AssignedVeterinarian, id, new(service.Id, null, 1m));
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await transition.CommitAsync(Cancellation);
        Assert.Equal(HttpStatusCode.Conflict, (await pending).StatusCode);
        Assert.Empty((await GetAsync(staff.Administrator, id)).LineItems);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    private static decimal Number(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>Adding, changing and removing.</summary>
    private static Func<Task<HttpResponseMessage>>[] Changes(HttpClient client, Guid id, Guid lineItemId, Guid serviceId)
    {
        var path = $"/api/appointments/{id}/line-items";
        return
        [
            () => AddAsync(client, id, new(serviceId, null, 1m)),
            () => client.PutAsJsonAsync($"{path}/{lineItemId}", new ChangeLineItemRequest(5m), Cancellation),
            () => client.DeleteAsync($"{path}/{lineItemId}", Cancellation),
        ];
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid id, AddLineItemRequest request) =>
        client.PostAsJsonAsync($"/api/appointments/{id}/line-items", request, Cancellation);

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client, Guid id, AppointmentStatus to, string? reason) =>
        client.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to.ToString(), reason), Cancellation);

    private static async Task<AppointmentResponse> AddedAsync(Staff staff, Guid id, AddLineItemRequest request)
    {
        var response = await AddAsync(staff.AssignedVeterinarian, id, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
    }

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static async Task<List<AuditEntryResponse>> AuditAsync(Staff staff, Guid id) =>
        (await staff.Administrator.GetFromJsonAsync<List<AuditEntryResponse>>(
            $"/api/appointments/{id}/audit", Cancellation))!;

    /// <summary>Also asserts that the appointment, its items and its audit log stay as they were.</summary>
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

    private async Task<(Guid AppointmentId, Guid LineItemId, Guid ServiceId)> AppointmentWithItemAsync(Staff staff)
    {
        var service = await ServiceAsync(staff, 10m);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.InProgress, staff.VeterinarianId, Slot);
        var appointment = await AddedAsync(staff, id, new(service.Id, null, 1m));
        return (id, Assert.Single(appointment.LineItems).Id, service.Id);
    }

    private static async Task<ServiceResponse> ServiceAsync(Staff staff, decimal price)
    {
        var code = Guid.NewGuid().ToString("N")[..16];
        var response = await staff.Administrator.PostAsJsonAsync(
            "/api/services", new ServiceRequest(code, $"Service {code}", "Examination", 30, price), Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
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
