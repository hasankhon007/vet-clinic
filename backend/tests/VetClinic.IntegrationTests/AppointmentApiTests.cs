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

/// <summary>Every test has its own veterinarian, so that the appointments of other tests cannot overlap.</summary>
public class AppointmentApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Now = FixedTimeApi.Now;

    /// <summary>10:00 on the next day.</summary>
    private static readonly DateTimeOffset Slot = Now.AddHours(25);

    public static TheoryData<AppointmentStatus> StatusesOtherThanScheduled =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.Scheduled)];

    public static TheoryData<AppointmentStatus> StatusesOtherThanCancelled =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.Cancelled)];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Booked_appointment_is_scheduled_by_the_current_administrator_and_read_by_staff()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        using var vet = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var veterinarian = await api.CreateVeterinarianAsync();
        var pet = await api.CreatePetAsync();

        var response = await admin.PostAsJsonAsync(
            "/api/appointments",
            new BookAppointmentRequest(pet.Id, veterinarian, "2030-01-08T15:00:00+05:00", 45, " Limping "),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        AppointmentAssert.Same(
            new AppointmentResponse(
                created.Id, pet.Id, pet.Name, veterinarian, "Test Employee",
                me.EmployeeId!.Value, "Seeded Administrator",
                Slot, 45, Slot.AddMinutes(45), "Limping", null, null, null, null, "Scheduled", true, false,
                [new("CheckedIn", false), new("Cancelled", true)], [], 0m, [], [], 0m, false),
            created);
        Assert.Equal(TimeSpan.Zero, created.StartTime.Offset);
        Assert.Equal($"/api/appointments/{created.Id}", response.Headers.Location?.OriginalString);
        AppointmentAssert.Same(created, await GetAsync(admin, created.Id));
        AppointmentAssert.Same(
            created with { AvailableTransitions = [], CanBeRescheduled = false }, await GetAsync(vet, created.Id));
    }

    // BR-5
    [Fact]
    public async Task Omitted_duration_gives_30_minutes()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var pet = await api.CreatePetAsync();
        var veterinarian = await api.CreateVeterinarianAsync();

        var response = await admin.PostAsJsonAsync(
            "/api/appointments",
            new { petId = pet.Id, veterinarianId = veterinarian, startTime = Text(Slot), complaint = "Limping" },
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
        Assert.Equal((30, Slot.AddMinutes(30)), (created.DurationMinutes, created.EndTime));
    }

    // BR-5
    [Fact]
    public async Task Appointment_may_start_now_but_not_a_second_earlier()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();

        var past = await BookAsync(admin, request with { StartTime = Text(Now.AddSeconds(-1)) });
        var present = await BookAsync(admin, request with { StartTime = Text(Now) });

        await AssertFieldErrorAsync(past, "startTime");
        Assert.Equal(HttpStatusCode.Created, present.StatusCode);
    }

    [Theory]
    [InlineData("startTime", null)]
    [InlineData("startTime", "")]
    [InlineData("startTime", "2030-01-08")]
    [InlineData("startTime", "2030-01-08T10:00:00")]
    [InlineData("startTime", "2030-02-30T10:00:00Z")]
    [InlineData("startTime", "2030-01-06T10:00:00Z")]
    [InlineData("durationMinutes", "0")]
    [InlineData("durationMinutes", "-1")]
    [InlineData("complaint", null)]
    [InlineData("complaint", "  ")]
    public async Task Missing_or_invalid_field_returns_400_naming_it_on_booking_and_rescheduling(
        string field, string? value)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var valid = await ValidRequestAsync();
        var existing = await CreateAsync(admin, valid);
        var free = valid with { StartTime = Text(Slot.AddHours(1)) };
        var request = field switch
        {
            "startTime" => free with { StartTime = value },
            "durationMinutes" => free with { DurationMinutes = int.Parse(value!, CultureInfo.InvariantCulture) },
            _ => free with { Complaint = value },
        };

        var book = await BookAsync(admin, request);
        var reschedule = await RescheduleAsync(admin, existing.Id, Changes(request));

        await AssertFieldErrorAsync(book, field);
        await AssertFieldErrorAsync(reschedule, field);
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
        Assert.Equal(1, await CountAsync(existing.VeterinarianId));
    }

    [Fact]
    public async Task Duration_that_ends_after_the_last_possible_date_returns_400()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();

        var response = await BookAsync(
            admin, request with { StartTime = "9999-12-31T23:59:00Z", DurationMinutes = int.MaxValue });

        await AssertFieldErrorAsync(response, "durationMinutes");
    }

    [Theory]
    [InlineData(2000, HttpStatusCode.Created)]
    [InlineData(2001, HttpStatusCode.BadRequest)]
    public async Task Complaint_is_accepted_up_to_2000_characters(int length, HttpStatusCode expected)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();

        var response = await BookAsync(admin, request with { Complaint = new string('c', length) });

        Assert.Equal(expected, response.StatusCode);
    }

    // The duration has a default only when booking, so that leaving it out cannot shorten an appointment.
    [Fact]
    public async Task Rescheduling_without_a_duration_returns_400_and_changes_nothing()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var existing = await CreateAsync(admin, request with { DurationMinutes = 60 });

        var response = await RescheduleAsync(admin, existing.Id, Changes(request) with { DurationMinutes = null });

        await AssertFieldErrorAsync(response, "durationMinutes");
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("unknown")]
    [InlineData("administrator")]
    public async Task Assignee_who_is_not_a_veterinarian_returns_400_on_booking_and_rescheduling(string assignee)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var me = (await admin.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation))!;
        var valid = await ValidRequestAsync();
        var existing = await CreateAsync(admin, valid);
        Guid? assigneeId = assignee switch
        {
            "missing" => null,
            "unknown" => Guid.NewGuid(),
            _ => me.EmployeeId,
        };
        var otherPet = await api.CreatePetAsync();
        var request = valid with { PetId = otherPet.Id, VeterinarianId = assigneeId };

        var book = await BookAsync(admin, request);
        var reschedule = await RescheduleAsync(admin, existing.Id, Changes(request));

        await AssertFieldErrorAsync(book, "veterinarianId");
        await AssertFieldErrorAsync(reschedule, "veterinarianId");
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
        Assert.Equal(0, await CountOfPetAsync(otherPet.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_or_unknown_pet_returns_400_and_books_nothing(bool unknown)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync() with { PetId = unknown ? Guid.NewGuid() : null };

        var response = await BookAsync(admin, request);

        await AssertFieldErrorAsync(response, "petId");
        Assert.Equal(0, await CountAsync(request.VeterinarianId!.Value));
    }

    // A19
    [Fact]
    public async Task Deleted_pet_returns_409_and_books_nothing()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        (await admin.DeleteAsync($"/api/pets/{request.PetId}", Cancellation)).EnsureSuccessStatusCode();

        var response = await BookAsync(admin, request);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(0, await CountAsync(request.VeterinarianId!.Value));
    }

    // BR-4, AC-9: against an appointment from 10:00 to 10:30.
    [Theory]
    [InlineData(0, 30)]
    [InlineData(-29, 30)]
    [InlineData(29, 30)]
    [InlineData(10, 10)]
    [InlineData(-10, 60)]
    public async Task Overlap_returns_409_on_booking_and_rescheduling_and_changes_nothing(int offset, int duration)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        await CreateAsync(admin, request);
        var movable = await CreateAsync(admin, request with { StartTime = Text(Slot.AddHours(3)) });
        var overlapping = request with { StartTime = Text(Slot.AddMinutes(offset)), DurationMinutes = duration };

        var book = await BookAsync(admin, overlapping);
        var reschedule = await RescheduleAsync(admin, movable.Id, Changes(overlapping));

        await AssertProblemAsync(book, HttpStatusCode.Conflict);
        await AssertProblemAsync(reschedule, HttpStatusCode.Conflict);
        AppointmentAssert.Same(movable, await GetAsync(admin, movable.Id));
        Assert.Equal(2, await CountAsync(movable.VeterinarianId));
    }

    // BR-4, AC-9
    [Fact]
    public async Task Appointments_back_to_back_are_booked_and_rescheduled()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        await CreateAsync(admin, request);

        var after = await BookAsync(admin, request with { StartTime = Text(Slot.AddMinutes(30)) });
        var before = await BookAsync(admin, request with { StartTime = Text(Slot.AddMinutes(-30)) });
        var movable = await CreateAsync(admin, request with { StartTime = Text(Slot.AddHours(3)) });
        var moved = await RescheduleAsync(
            admin, movable.Id, Changes(request with { StartTime = Text(Slot.AddMinutes(60)) }));

        Assert.Equal(HttpStatusCode.Created, after.StatusCode);
        Assert.Equal(HttpStatusCode.Created, before.StatusCode);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
    }

    [Fact]
    public async Task Two_veterinarians_can_have_appointments_at_the_same_time()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        await CreateAsync(admin, await ValidRequestAsync());

        var response = await BookAsync(admin, await ValidRequestAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // BR-4
    [Fact]
    public async Task Cancelled_appointment_does_not_block_its_slot()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var booked = await ValidRequestAsync();
        var moved = await ValidRequestAsync();
        await api.CreateAppointmentAsync(AppointmentStatus.Cancelled, booked.VeterinarianId!.Value, Slot);
        await api.CreateAppointmentAsync(AppointmentStatus.Cancelled, moved.VeterinarianId!.Value, Slot);
        var movable = await CreateAsync(admin, moved with { StartTime = Text(Slot.AddHours(3)) });

        var book = await BookAsync(admin, booked);
        var reschedule = await RescheduleAsync(admin, movable.Id, Changes(moved));

        Assert.Equal(HttpStatusCode.Created, book.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reschedule.StatusCode);
    }

    // BR-4
    [Theory]
    [MemberData(nameof(StatusesOtherThanCancelled))]
    public async Task Appointment_in_any_other_status_blocks_its_slot(AppointmentStatus status)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        await api.CreateAppointmentAsync(status, request.VeterinarianId!.Value, Slot);

        var response = await BookAsync(admin, request);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Rescheduled_fields_are_returned_by_a_following_get_and_the_pet_stays()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, await ValidRequestAsync());
        var otherPet = await api.CreatePetAsync();
        var otherVeterinarian = await api.CreateVeterinarianAsync();

        // A6: a pet ID in the body is not part of a change and has no effect. The new time overlaps the old one.
        var response = await admin.PutAsJsonAsync(
            $"/api/appointments/{created.Id}",
            new BookAppointmentRequest(otherPet.Id, otherVeterinarian, Text(Slot.AddMinutes(15)), 20, "Coughing"),
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = created with
        {
            VeterinarianId = otherVeterinarian,
            StartTime = Slot.AddMinutes(15),
            DurationMinutes = 20,
            EndTime = Slot.AddMinutes(35),
            Complaint = "Coughing",
        };
        AppointmentAssert.Same(expected, (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!);
        AppointmentAssert.Same(expected, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Appointment_can_be_moved_within_its_own_slot()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var created = await CreateAsync(admin, request);

        var response = await RescheduleAsync(
            admin, created.Id, Changes(request with { StartTime = Text(Slot.AddMinutes(10)) }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Rescheduling_by_another_administrator_keeps_the_responsible_one()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var created = await CreateAsync(admin, request);
        var otherUser = await api.CreateUserAsync(Role.Administrator);
        using var other = await api.SignedInAsync(api.CreateClient(), otherUser.Email);

        var response = await RescheduleAsync(other, created.Id, Changes(request) with { Complaint = "Coughing" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AppointmentAssert.Same(created with { Complaint = "Coughing" }, await GetAsync(admin, created.Id));
    }

    // A6
    [Fact]
    public async Task Start_that_has_passed_can_be_kept_but_not_moved_within_the_past()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var start = Now.AddHours(-1);
        var id = await api.CreateAppointmentAsync(AppointmentStatus.Scheduled, veterinarian, start);
        var changes = new RescheduleAppointmentRequest(veterinarian, Text(start), 90, "Limping");

        var kept = await RescheduleAsync(admin, id, changes);
        var moved = await RescheduleAsync(admin, id, changes with { StartTime = Text(start.AddMinutes(30)) });

        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        await AssertFieldErrorAsync(moved, "startTime");
        var stored = await GetAsync(admin, id);
        Assert.Equal((start, 90), (stored.StartTime, stored.DurationMinutes));
    }

    // BR-5
    [Theory]
    [MemberData(nameof(StatusesOtherThanScheduled))]
    public async Task Changing_time_duration_veterinarian_or_complaint_outside_Scheduled_returns_409(
        AppointmentStatus status)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var veterinarian = await api.CreateVeterinarianAsync();
        var otherVeterinarian = await api.CreateVeterinarianAsync();
        var id = await api.CreateAppointmentAsync(status, veterinarian, Slot);
        var existing = await GetAsync(admin, id);
        var unchanged = new RescheduleAppointmentRequest(veterinarian, Text(Slot), 30, existing.Complaint);
        RescheduleAppointmentRequest[] changes =
        [
            unchanged with { StartTime = Text(Slot.AddHours(1)) },
            unchanged with { DurationMinutes = 45 },
            unchanged with { VeterinarianId = otherVeterinarian },
            unchanged with { Complaint = "Coughing" },
        ];

        foreach (var change in changes)
        {
            await AssertProblemAsync(await RescheduleAsync(admin, id, change), HttpStatusCode.Conflict);
        }

        Assert.Equal(status.ToString(), existing.Status);
        AppointmentAssert.Same(existing, await GetAsync(admin, id));
    }

    // BR-20
    [Fact]
    public async Task Deactivated_veterinarian_returns_409_on_booking_and_rescheduling()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, await ValidRequestAsync());
        var deactivated = await ValidRequestAsync();
        await DeactivateAsync(deactivated.VeterinarianId!.Value);

        var book = await BookAsync(admin, deactivated);
        var reschedule = await RescheduleAsync(admin, existing.Id, Changes(deactivated));

        await AssertProblemAsync(book, HttpStatusCode.Conflict);
        await AssertProblemAsync(reschedule, HttpStatusCode.Conflict);
        Assert.Equal(0, await CountAsync(deactivated.VeterinarianId.Value));
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
    }

    // BR-20
    [Fact]
    public async Task Rescheduling_that_keeps_a_deactivated_veterinarian_returns_409()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var existing = await CreateAsync(admin, request);
        await DeactivateAsync(existing.VeterinarianId);

        var response = await RescheduleAsync(
            admin, existing.Id, Changes(request with { StartTime = Text(Slot.AddHours(1)) }));

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
    }

    // BR-20: the request starts before the deactivation is committed, and must still see it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Booking_and_rescheduling_wait_for_a_deactivation_in_progress(bool reschedule)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, await ValidRequestAsync());
        var request = await ValidRequestAsync();
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var deactivation = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Employees.Where(employee => employee.Id == request.VeterinarianId)
            .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);

        var pending = reschedule
            ? RescheduleAsync(admin, existing.Id, Changes(request))
            : BookAsync(admin, request);
        while (!pending.IsCompleted && !await BlocksAnotherSessionAsync(dbContext))
        {
        }

        Assert.False(pending.IsCompleted);
        await deactivation.CommitAsync(Cancellation);
        await AssertProblemAsync(await pending, HttpStatusCode.Conflict);
        Assert.Equal(0, await CountAsync(request.VeterinarianId!.Value));
    }

    // AC-9
    [Fact]
    public async Task Two_parallel_requests_for_one_slot_book_one_appointment()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var otherPet = await api.CreatePetAsync();

        var responses = await Task.WhenAll(
            BookAsync(admin, request),
            BookAsync(admin, request with { PetId = otherPet.Id }));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        Assert.Equal(1, await CountAsync(request.VeterinarianId!.Value));
    }

    // Each new time is still taken by the other appointment, so neither can move, and neither may fail otherwise.
    [Fact]
    public async Task Two_parallel_requests_that_swap_veterinarians_return_409()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var first = await ValidRequestAsync();
        var second = await ValidRequestAsync();
        var firstBooked = await CreateAsync(admin, first);
        var secondBooked = await CreateAsync(admin, second);

        var responses = await Task.WhenAll(
            RescheduleAsync(admin, firstBooked.Id, Changes(second)),
            RescheduleAsync(admin, secondBooked.Id, Changes(first)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        AppointmentAssert.Same(firstBooked, await GetAsync(admin, firstBooked.Id));
        AppointmentAssert.Same(secondBooked, await GetAsync(admin, secondBooked.Id));
    }

    [Fact]
    public async Task Unknown_appointment_returns_404_on_get_and_rescheduling()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var id = Guid.NewGuid();

        var get = await admin.GetAsync($"/api/appointments/{id}", Cancellation);
        var reschedule = await RescheduleAsync(admin, id, Changes(await ValidRequestAsync()));

        await AssertProblemAsync(get, HttpStatusCode.NotFound);
        await AssertProblemAsync(reschedule, HttpStatusCode.NotFound);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_book_and_reschedule(Role? role, HttpStatusCode expected)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var request = await ValidRequestAsync();
        var existing = await CreateAsync(admin, request);
        using var client = await ClientAsync(role);
        var free = request with { StartTime = Text(Slot.AddHours(1)) };

        var book = await BookAsync(client, free);
        var reschedule = await RescheduleAsync(client, existing.Id, Changes(free));

        Assert.Equal(expected, book.StatusCode);
        Assert.Equal(expected, reschedule.StatusCode);
        AppointmentAssert.Same(existing, await GetAsync(admin, existing.Id));
        Assert.Equal(1, await CountAsync(existing.VeterinarianId));
    }

    // BR-18, BR-19
    [Theory]
    [InlineData(Role.PetOwner, HttpStatusCode.NotFound)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Appointment_of_another_owner_is_hidden_from_pet_owners_and_anonymous_requests(Role? role, HttpStatusCode expected)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, await ValidRequestAsync());
        using var client = await ClientAsync(role);

        var response = await client.GetAsync($"/api/appointments/{existing.Id}", Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    private static string Text(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);

    private static AppDbContext Database(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<AppDbContext>();

    private static RescheduleAppointmentRequest Changes(BookAppointmentRequest request) =>
        new(request.VeterinarianId, request.StartTime, request.DurationMinutes, request.Complaint);

    private static Task<HttpResponseMessage> BookAsync(HttpClient client, BookAppointmentRequest request) =>
        client.PostAsJsonAsync("/api/appointments", request, Cancellation);

    private static Task<HttpResponseMessage> RescheduleAsync(
        HttpClient client, Guid id, RescheduleAppointmentRequest request) =>
        client.PutAsJsonAsync($"/api/appointments/{id}", request, Cancellation);

    private static async Task<AppointmentResponse> CreateAsync(HttpClient admin, BookAppointmentRequest request)
    {
        var response = await BookAsync(admin, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Cancellation))!;
    }

    private static async Task<AppointmentResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", Cancellation))!;

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    // Reads pg_locks, because pg_stat_activity does not show connections opened after its first use in a transaction.
    private static async Task<bool> BlocksAnotherSessionAsync(AppDbContext dbContext) =>
        await dbContext.Database
            .SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM pg_locks WHERE NOT granted AND pg_backend_pid() = ANY (pg_blocking_pids(pid))""")
            .SingleAsync(Cancellation) > 0;

    /// <summary>A booking of a new pet with a new veterinarian for <see cref="Slot"/>.</summary>
    private async Task<BookAppointmentRequest> ValidRequestAsync()
    {
        var pet = await api.CreatePetAsync();
        return new BookAppointmentRequest(pet.Id, await api.CreateVeterinarianAsync(), Text(Slot), 30, "Limping");
    }

    private async Task<HttpClient> ClientAsync(Role? role) =>
        role is { } signedIn ? await fixedTime.CreateClientAsync(signedIn) : fixedTime.CreateClient();

    private async Task<int> CountAsync(Guid veterinarianId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return await Database(scope).Appointments.CountAsync(
            appointment => appointment.VeterinarianId == veterinarianId, Cancellation);
    }

    private async Task<int> CountOfPetAsync(Guid petId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return await Database(scope).Appointments.CountAsync(appointment => appointment.PetId == petId, Cancellation);
    }

    // Deactivation itself comes with increment 20.
    private async Task DeactivateAsync(Guid employeeId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        await Database(scope).Employees.Where(employee => employee.Id == employeeId)
            .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);
    }
}
