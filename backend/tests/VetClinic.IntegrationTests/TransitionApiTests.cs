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

/// <summary>
/// The transitions of TASK.md section 5 over HTTP. Starting statuses are stored directly. Every test has its own
/// veterinarian, so that the appointments of other tests cannot overlap.
/// </summary>
public class TransitionApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private const string Reason = "Entered by mistake";

    private static readonly DateTimeOffset Slot = FixedTimeApi.Now.AddHours(25);

    // Written out from TASK.md, so that a mistake in the table of the code is found.
    private static readonly Dictionary<string, Edge> Edges = new()
    {
        ["T1"] = new(Scheduled, CheckedIn, Role.Administrator, NeedsReason: false),
        ["T2"] = new(CheckedIn, InProgress, Role.Veterinarian, NeedsReason: false),
        ["T3"] = new(InProgress, Ready, Role.Veterinarian, NeedsReason: false),
        ["T4"] = new(Ready, Paid, Role.Administrator, NeedsReason: false),
        ["T5"] = new(Paid, Closed, Role.Administrator, NeedsReason: false),
        ["T6"] = new(InProgress, OnHold, Role.Veterinarian, NeedsReason: true),
        ["T7"] = new(OnHold, InProgress, Role.Veterinarian, NeedsReason: false),
        ["T8"] = new(Scheduled, Cancelled, Role.Administrator, NeedsReason: true),
        ["T9"] = new(CheckedIn, Cancelled, Role.Administrator, NeedsReason: true),
        ["R1"] = new(CheckedIn, Scheduled, Role.Administrator, NeedsReason: true),
        ["R2"] = new(InProgress, CheckedIn, Role.Administrator, NeedsReason: true),
        ["R3"] = new(Ready, InProgress, Role.Administrator, NeedsReason: true),
        ["R4"] = new(Paid, Ready, Role.Administrator, NeedsReason: true),
    };

    public static TheoryData<string> AllEdges => new(Edges.Keys);

    // T3 cannot succeed before line items exist (increment 15).
    public static TheoryData<string> EdgesThatCanSucceed => new(Edges.Keys.Where(name => name != "T3"));

    public static TheoryData<string> EdgesWithReason =>
        new(Edges.Where(edge => edge.Value.NeedsReason).Select(edge => edge.Key));

    public static TheoryData<AppointmentStatus, AppointmentStatus> UnlistedPairs
    {
        get
        {
            var pairs = new TheoryData<AppointmentStatus, AppointmentStatus>();
            foreach (var from in Enum.GetValues<AppointmentStatus>())
            {
                foreach (var to in Enum.GetValues<AppointmentStatus>())
                {
                    if (!Edges.Values.Any(edge => edge.From == from && edge.To == to))
                    {
                        pairs.Add(from, to);
                    }
                }
            }

            return pairs;
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // AC-4, BR-2
    [Theory]
    [MemberData(nameof(EdgesThatCanSucceed))]
    public async Task Listed_transition_succeeds_for_its_actor_and_is_recorded(string name)
    {
        var edge = Edges[name];
        using var staff = await StaffAsync();
        var actor = staff.Client(edge.Actor);
        var me = (await actor.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var id = await api.CreateAppointmentAsync(edge.From, staff.VeterinarianId, Slot);

        var response = await MoveAsync(actor, id, edge.To, edge.NeedsReason ? $" {Reason} " : null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        Assert.Equal(edge.To.ToString(), changed.Status);
        AppointmentAssert.Same(changed, await GetAsync(actor, id));
        var entry = Assert.Single(await AuditAsync(staff.Administrator, id));
        Assert.Equal(
            new AuditEntryResponse(
                entry.Id,
                me.Id,
                edge.Actor == Role.Administrator ? "Seeded Administrator" : "Test Employee",
                FixedTimeApi.Now,
                "StatusChanged",
                edge.From.ToString(),
                edge.To.ToString(),
                edge.NeedsReason ? Reason : null),
            entry);
    }

    // T3: the success test comes with line items in increment 15.
    [Fact]
    public async Task T3_returns_409_naming_what_is_missing_and_changes_nothing()
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(InProgress, staff.VeterinarianId, Slot);

        var withoutDiagnosis = await MoveAsync(staff.AssignedVeterinarian, id, Ready);
        await SetDiagnosisAsync(id, "Otitis");
        var withDiagnosis = await MoveAsync(staff.AssignedVeterinarian, id, Ready);

        Assert.Equal(
            "The appointment cannot move to Ready yet. The diagnosis is not filled in. There are no line items.",
            await ProblemDetailAsync(withoutDiagnosis, HttpStatusCode.Conflict));
        Assert.Equal(
            "The appointment cannot move to Ready yet. There are no line items.",
            await ProblemDetailAsync(withDiagnosis, HttpStatusCode.Conflict));
        await AssertUnchangedAsync(staff, id, InProgress);
    }

    [Fact]
    public void Listed_and_unlisted_pairs_together_are_all_64_pairs()
    {
        Assert.Equal(13, Edges.Count);
        Assert.Equal(51, UnlistedPairs.Count);
    }

    // AC-4
    [Theory]
    [MemberData(nameof(UnlistedPairs))]
    public async Task Unlisted_transition_returns_409_and_changes_nothing(AppointmentStatus from, AppointmentStatus to)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(from, staff.VeterinarianId, Slot);

        foreach (var actor in new[] { staff.Administrator, staff.AssignedVeterinarian })
        {
            var response = await MoveAsync(actor, id, to, Reason);

            // The message tells it from a failed data guard, which is also a 409.
            Assert.Equal(
                $"An appointment cannot move from {from} to {to}.",
                await ProblemDetailAsync(response, HttpStatusCode.Conflict));
        }

        await AssertUnchangedAsync(staff, id, from);
    }

    // AC-4, and AC-6 for R1 to R4. Without a reason, because the actor is checked first.
    [Theory]
    [MemberData(nameof(AllEdges))]
    public async Task Transition_by_the_wrong_role_returns_403_and_changes_nothing(string name)
    {
        var edge = Edges[name];
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(edge.From, staff.VeterinarianId, Slot);
        var other = edge.Actor == Role.Administrator ? staff.AssignedVeterinarian : staff.Administrator;

        var response = await MoveAsync(other, id, edge.To);

        await ProblemDetailAsync(response, HttpStatusCode.Forbidden);
        await AssertUnchangedAsync(staff, id, edge.From);
    }

    [Theory]
    [InlineData("T2")]
    [InlineData("T3")]
    [InlineData("T6")]
    [InlineData("T7")]
    public async Task Transition_by_an_unassigned_veterinarian_returns_403_and_changes_nothing(string name)
    {
        var edge = Edges[name];
        using var staff = await StaffAsync();
        using var unassigned = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var id = await api.CreateAppointmentAsync(edge.From, staff.VeterinarianId, Slot);

        var response = await MoveAsync(unassigned, id, edge.To, Reason);

        await ProblemDetailAsync(response, HttpStatusCode.Forbidden);
        await AssertUnchangedAsync(staff, id, edge.From);
    }

    // AC-4, and AC-6 for R1 to R4
    [Theory]
    [MemberData(nameof(EdgesWithReason))]
    public async Task Missing_or_blank_reason_returns_400_and_changes_nothing(string name)
    {
        var edge = Edges[name];
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(edge.From, staff.VeterinarianId, Slot);

        foreach (var reason in new[] { null, "  " })
        {
            await AssertFieldErrorAsync(await MoveAsync(staff.Client(edge.Actor), id, edge.To, reason), "reason");
        }

        await AssertUnchangedAsync(staff, id, edge.From);
    }

    [Theory]
    [InlineData(1000, HttpStatusCode.OK)]
    [InlineData(1001, HttpStatusCode.BadRequest)]
    public async Task Reason_is_accepted_up_to_1000_characters(int length, HttpStatusCode expected)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);

        var response = await MoveAsync(staff.Administrator, id, Cancelled, new string('r', length));

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Finished")]
    [InlineData("checkedin")]
    [InlineData("1")]
    public async Task Missing_or_unknown_target_returns_400_and_changes_nothing(string? to)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);

        var response = await staff.Administrator.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to, null), Cancellation);

        await AssertFieldErrorAsync(response, "to");
        await AssertUnchangedAsync(staff, id, Scheduled);
    }

    [Fact]
    public async Task Unknown_appointment_returns_404()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);

        var response = await MoveAsync(admin, Guid.NewGuid(), CheckedIn);

        await ProblemDetailAsync(response, HttpStatusCode.NotFound);
    }

    // BR-18
    [Theory]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_staff_may_ask_for_a_transition(Role? role, HttpStatusCode expected)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);
        using var client = role is { } signedIn
            ? await fixedTime.CreateClientAsync(signedIn)
            : fixedTime.CreateClient();

        var response = await MoveAsync(client, id, CheckedIn);

        Assert.Equal(expected, response.StatusCode);
        await AssertUnchangedAsync(staff, id, Scheduled);
    }

    // BR-1: the UI builds its buttons from this list.
    [Fact]
    public async Task Appointment_lists_the_transitions_that_its_reader_may_ask_for()
    {
        using var staff = await StaffAsync();
        using var unassigned = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var id = await api.CreateAppointmentAsync(CheckedIn, staff.VeterinarianId, Slot);
        AvailableTransitionResponse[] forAdministrator = [new("Scheduled", true), new("Cancelled", true)];
        AvailableTransitionResponse[] forAssigned = [new("InProgress", false)];

        Assert.Equal(forAdministrator, await ReadAsync(staff.Administrator));
        Assert.Equal(forAssigned, await ReadAsync(staff.AssignedVeterinarian));
        Assert.Empty(await ReadAsync(unassigned));

        // The same from the page and the list, in the order of the statuses.
        async Task<IEnumerable<AvailableTransitionResponse>> ReadAsync(HttpClient client)
        {
            var single = await GetAsync(client, id);
            var list = (await client.GetFromJsonAsync<AppointmentListResponse>(
                $"/api/appointments?veterinarianId={staff.VeterinarianId}", Cancellation))!;
            AppointmentAssert.Same(single, Assert.Single(list.Items));
            return single.AvailableTransitions.OrderBy(transition => Enum.Parse<AppointmentStatus>(transition.To));
        }
    }

    [Fact]
    public async Task Two_parallel_requests_for_one_transition_change_and_record_it_once()
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);

        var responses = await Task.WhenAll(
            MoveAsync(staff.Administrator, id, CheckedIn), MoveAsync(staff.Administrator, id, CheckedIn));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        Assert.Single(await AuditAsync(staff.Administrator, id));
    }

    // BR-2: a trigger makes the database refuse one of the two writes of this appointment.
    [Theory]
    [InlineData("Appointments", "UPDATE", "Id")]
    [InlineData("AuditEntries", "INSERT", "AppointmentId")]
    public async Task Status_and_audit_entry_are_both_discarded_when_one_cannot_be_saved(
        string table, string operation, string column)
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);
        var refuse =
            $"""
            CREATE OR REPLACE FUNCTION refuse_write_in_test() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Refused by the test.';
            END;
            $$;
            CREATE TRIGGER "TR_Test_Refuse" BEFORE {operation} ON "{table}"
            FOR EACH ROW WHEN (NEW."{column}" = '{id}') EXECUTE FUNCTION refuse_write_in_test();
            """;
        var allow = $"""DROP TRIGGER "TR_Test_Refuse" ON "{table}";""";
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        await database.ExecuteSqlRawAsync(refuse, Cancellation);
        try
        {
            var response = await MoveAsync(staff.Administrator, id, CheckedIn);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            await AssertUnchangedAsync(staff, id, Scheduled);
        }
        finally
        {
            await database.ExecuteSqlRawAsync(allow, CancellationToken.None);
        }

        // The same request succeeds now, so nothing but the refused write made it fail.
        Assert.Equal(HttpStatusCode.OK, (await MoveAsync(staff.Administrator, id, CheckedIn)).StatusCode);
        Assert.Single(await AuditAsync(staff.Administrator, id));
    }

    // A booking holds the row of the veterinarian. Going on without it could end in a deadlock on the overlap rule.
    [Fact]
    public async Task Transition_waits_for_a_booking_of_the_same_veterinarian_in_progress()
    {
        using var staff = await StaffAsync();
        var id = await api.CreateAppointmentAsync(Scheduled, staff.VeterinarianId, Slot);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var booking = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {staff.VeterinarianId} FOR UPDATE""", Cancellation);

        var pending = MoveAsync(staff.Administrator, id, CheckedIn);
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await booking.CommitAsync(Cancellation);
        Assert.Equal(HttpStatusCode.OK, (await pending).StatusCode);
    }

    private static Task<HttpResponseMessage> MoveAsync(
        HttpClient client, Guid id, AppointmentStatus to, string? reason = null) =>
        client.PostAsJsonAsync(
            $"/api/appointments/{id}/transitions", new TransitionRequest(to.ToString(), reason), Cancellation);

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static async Task<List<AuditEntryResponse>> AuditAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<List<AuditEntryResponse>>($"/api/appointments/{id}/audit", Cancellation))!;

    private static async Task AssertUnchangedAsync(Staff staff, Guid id, AppointmentStatus status)
    {
        Assert.Equal(status.ToString(), (await GetAsync(staff.Administrator, id)).Status);
        Assert.Empty(await AuditAsync(staff.Administrator, id));
    }

    private static async Task<string?> ProblemDetailAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return problem.GetProperty("detail").GetString();
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    // Editing the medical record itself comes with increment 14.
    private async Task SetDiagnosisAsync(Guid id, string diagnosis)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments
            .Where(appointment => appointment.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(appointment => appointment.Diagnosis, diagnosis), Cancellation);
    }

    private async Task<Staff> StaffAsync()
    {
        var user = await api.CreateUserAsync(Role.Veterinarian);
        var veterinarian = await fixedTime.CreateClientAsync(user.Email);
        var me = (await veterinarian.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        return new Staff(await fixedTime.CreateClientAsync(Role.Administrator), veterinarian, me.EmployeeId!.Value);
    }

    private sealed record Edge(AppointmentStatus From, AppointmentStatus To, Role Actor, bool NeedsReason);

    /// <summary>The seeded administrator and a new veterinarian, to whom the test assigns its appointment.</summary>
    private sealed record Staff(HttpClient Administrator, HttpClient AssignedVeterinarian, Guid VeterinarianId) : IDisposable
    {
        public HttpClient Client(Role role) => role == Role.Administrator ? Administrator : AssignedVeterinarian;

        public void Dispose()
        {
            Administrator.Dispose();
            AssignedVeterinarian.Dispose();
        }
    }
}
