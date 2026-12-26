using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

/// <summary>Deleting owners and pets: BR-15, BR-16, AC-13 and A19.</summary>
public class SoftDeleteApiTests(ApiFixture api, FixedTimeApi fixedTime) : IClassFixture<FixedTimeApi>
{
    private static readonly DateTimeOffset Now = FixedTimeApi.Now;

    public static TheoryData<AppointmentStatus> OpenStatuses =>
        [.. Enum.GetValues<AppointmentStatus>()
            .Where(status => status is not (AppointmentStatus.Closed or AppointmentStatus.Cancelled))];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // BR-16
    [Theory]
    [MemberData(nameof(OpenStatuses))]
    public async Task Open_appointment_keeps_the_pet_and_its_owner_from_being_deleted(AppointmentStatus status)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        var otherPet = await CreatePetAsync(admin, owner.Id);
        var veterinarian = await api.CreateVeterinarianAsync();
        await api.CreateAppointmentAsync(AppointmentStatus.Closed, veterinarian, Now.AddDays(-1), petId: pet.Id);
        await api.CreateAppointmentAsync(status, veterinarian, Now, petId: pet.Id);

        var deletePet = await admin.DeleteAsync($"/api/pets/{pet.Id}", Cancellation);
        var deleteOwner = await admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation);

        await AssertConflictAsync(deletePet);
        await AssertConflictAsync(deleteOwner);
        Assert.Equal(owner, await GetOwnerAsync(admin, owner.Id));
        Assert.Equal(pet, await GetPetAsync(admin, pet.Id));
        Assert.Equal(otherPet, await GetPetAsync(admin, otherPet.Id));
    }

    // BR-15, BR-16, AC-13
    [Fact]
    public async Task Deleted_pet_leaves_lists_and_search_and_its_past_appointments_stay_readable()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        using var vet = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        var otherPet = await CreatePetAsync(admin, owner.Id);
        var past = await CreatePastAppointmentsAsync(pet.Id);

        var response = await admin.DeleteAsync($"/api/pets/{pet.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var staff in new[] { admin, vet })
        {
            Assert.Empty(await ListAsync<PetResponse>(staff, $"/api/pets?search={pet.Name}"));
            Assert.Empty(await ListAsync<PetResponse>(staff, $"/api/pets?search={pet.ChipNumber}"));
            Assert.Equal([otherPet], await ListAsync<PetResponse>(staff, $"/api/pets?ownerId={owner.Id}"));
            Assert.DoesNotContain(await ListAsync<PetResponse>(staff, "/api/pets"), listed => listed.Id == pet.Id);
            Assert.Equal(pet with { IsDeleted = true }, await GetPetAsync(staff, pet.Id));
            await AssertReadableAsync(staff, past, pet);
        }

        Assert.Equal(owner, await GetOwnerAsync(admin, owner.Id));
        Assert.Equal(Now, await PetDeletedAtAsync(pet.Id));
    }

    // BR-15, BR-16
    [Fact]
    public async Task Deleted_owner_leaves_lists_and_search_together_with_all_their_pets()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        using var vet = await fixedTime.CreateClientAsync(Role.Veterinarian);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        var otherPet = await CreatePetAsync(admin, owner.Id);
        var past = await CreatePastAppointmentsAsync(pet.Id);

        var response = await admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Now, await PetDeletedAtAsync(pet.Id));
        Assert.Equal(Now, await PetDeletedAtAsync(otherPet.Id));
        foreach (var staff in new[] { admin, vet })
        {
            Assert.Empty(await ListAsync<OwnerResponse>(staff, $"/api/owners?search={Uri.EscapeDataString(owner.FullName)}"));
            Assert.Empty(await ListAsync<OwnerResponse>(staff, $"/api/owners?search={Uri.EscapeDataString(owner.Phone)}"));
            Assert.DoesNotContain(await ListAsync<OwnerResponse>(staff, "/api/owners"), listed => listed.Id == owner.Id);
            Assert.Empty(await ListAsync<PetResponse>(staff, $"/api/pets?ownerId={owner.Id}"));
            Assert.Empty(await ListAsync<PetResponse>(staff, $"/api/pets?search={otherPet.Name}"));
            Assert.Equal(owner with { IsDeleted = true }, await GetOwnerAsync(staff, owner.Id));
            Assert.Equal(pet with { IsDeleted = true }, await GetPetAsync(staff, pet.Id));
            await AssertReadableAsync(staff, past, pet);
        }
    }

    [Fact]
    public async Task Deleting_an_owner_keeps_the_time_at_which_a_pet_was_deleted_before()
    {
        using var realTimeAdmin = await api.CreateClientAsync(Role.Administrator);
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        await DeleteAsync(realTimeAdmin, $"/api/pets/{pet.Id}");
        var deletedAt = await PetDeletedAtAsync(pet.Id);

        await DeleteAsync(admin, $"/api/owners/{owner.Id}");

        Assert.NotNull(deletedAt);
        Assert.NotEqual(Now, deletedAt);
        Assert.Equal(deletedAt, await PetDeletedAtAsync(pet.Id));
    }

    // A14
    [Fact]
    public async Task Deleted_owner_loses_the_issued_token_and_cannot_sign_in()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var login = new CreateOwnerLoginRequest($"{Guid.NewGuid():N}@test.local", api.Password);
        (await admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", login, Cancellation)).EnsureSuccessStatusCode();
        using var client = await api.SignedInAsync(api.CreateClient(), login.Email!);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me", Cancellation)).StatusCode);

        await DeleteAsync(admin, $"/api/owners/{owner.Id}");

        var withIssuedToken = await client.GetAsync("/api/auth/me", Cancellation);
        var newSignIn = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(login.Email, api.Password), Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, withIssuedToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, newSignIn.StatusCode);
    }

    // A19
    [Fact]
    public async Task Updating_or_deleting_a_deleted_pet_returns_409_and_changes_nothing()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        await DeleteAsync(admin, $"/api/pets/{pet.Id}");
        using var laterAdmin = await api.CreateClientAsync(Role.Administrator);

        var update = await admin.PutAsJsonAsync($"/api/pets/{pet.Id}", PetChanges(), Cancellation);
        var delete = await laterAdmin.DeleteAsync($"/api/pets/{pet.Id}", Cancellation);

        await AssertConflictAsync(update);
        await AssertConflictAsync(delete);
        Assert.Equal(pet with { IsDeleted = true }, await GetPetAsync(admin, pet.Id));
        Assert.Equal(Now, await PetDeletedAtAsync(pet.Id));
    }

    // A19
    [Fact]
    public async Task Changing_or_adding_to_a_deleted_owner_returns_409_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        await DeleteAsync(admin, $"/api/owners/{owner.Id}");
        var login = new CreateOwnerLoginRequest($"{Guid.NewGuid():N}@test.local", api.Password);

        HttpResponseMessage[] responses =
        [
            await admin.PutAsJsonAsync($"/api/owners/{owner.Id}", OwnerChanges(), Cancellation),
            await admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation),
            await admin.PostAsJsonAsync("/api/pets", NewPet(owner.Id), Cancellation),
            await admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", login, Cancellation),
        ];

        foreach (var response in responses)
        {
            await AssertConflictAsync(response);
        }

        Assert.Equal(owner with { IsDeleted = true }, await GetOwnerAsync(admin, owner.Id));
        Assert.Equal((0, 0), await CountPetsAndAccountsAsync(owner.Id, login.Email!));
    }

    [Theory]
    [InlineData("/api/owners")]
    [InlineData("/api/pets")]
    public async Task Deleting_an_unknown_record_returns_404(string path)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);

        var response = await admin.DeleteAsync($"{path}/{Guid.NewGuid()}", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_delete_owners_and_pets(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var deletePet = await client.DeleteAsync($"/api/pets/{pet.Id}", Cancellation);
        var deleteOwner = await client.DeleteAsync($"/api/owners/{owner.Id}", Cancellation);

        Assert.Equal(expected, deletePet.StatusCode);
        Assert.Equal(expected, deleteOwner.StatusCode);
        Assert.Equal(pet, await GetPetAsync(admin, pet.Id));
        Assert.Equal(owner, await GetOwnerAsync(admin, owner.Id));
    }

    // BR-16: the deletion starts before the booking is committed, and must still see it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deletion_waits_for_a_booking_in_progress(bool deleteOwner)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        var veterinarian = await api.CreateVeterinarianAsync();
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var booking = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Pets" WHERE "Id" = {pet.Id} FOR UPDATE""", Cancellation);
        dbContext.Appointments.Add(new Appointment(pet.Id, veterinarian, veterinarian, Now, 30, "Limping", Now));
        await dbContext.SaveChangesAsync(Cancellation);

        var pending = admin.DeleteAsync(
            deleteOwner ? $"/api/owners/{owner.Id}" : $"/api/pets/{pet.Id}", Cancellation);
        await WaitUntilBlockedAsync(pending, dbContext);
        await booking.CommitAsync(Cancellation);

        await AssertConflictAsync(await pending);
        Assert.Equal(pet, await GetPetAsync(admin, pet.Id));
        Assert.Equal(owner, await GetOwnerAsync(admin, owner.Id));
    }

    // BR-16, A19: the request starts before the deletion is committed, and must still see it.
    [Theory]
    [InlineData("book")]
    [InlineData("update")]
    public async Task Writes_to_a_pet_wait_for_its_deletion_in_progress(string write)
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = await CreatePetAsync(admin, owner.Id);
        var veterinarian = await api.CreateVeterinarianAsync();
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var deletion = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Pets.Where(stored => stored.Id == pet.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.DeletedAt, Now), Cancellation);

        var pending = write == "book"
            ? admin.PostAsJsonAsync(
                "/api/appointments",
                new BookAppointmentRequest(pet.Id, veterinarian, "2030-01-08T10:00:00Z", 30, "Limping"),
                Cancellation)
            : admin.PutAsJsonAsync($"/api/pets/{pet.Id}", PetChanges(), Cancellation);
        await WaitUntilBlockedAsync(pending, dbContext);
        await deletion.CommitAsync(Cancellation);

        await AssertConflictAsync(await pending);
        Assert.Equal(pet with { IsDeleted = true }, await GetPetAsync(admin, pet.Id));
        Assert.False(await dbContext.Appointments.AnyAsync(stored => stored.PetId == pet.Id, Cancellation));
    }

    // BR-16, A19: the same for an owner. No active pet and no login may end up under a deleted one.
    [Theory]
    [InlineData("pet")]
    [InlineData("login")]
    [InlineData("update")]
    public async Task Writes_to_an_owner_wait_for_their_deletion_in_progress(string write)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var login = new CreateOwnerLoginRequest($"{Guid.NewGuid():N}@test.local", api.Password);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var deletion = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Owners.Where(stored => stored.Id == owner.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(stored => stored.DeletedAt, Now), Cancellation);

        var pending = write switch
        {
            "pet" => admin.PostAsJsonAsync("/api/pets", NewPet(owner.Id), Cancellation),
            "login" => admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", login, Cancellation),
            _ => admin.PutAsJsonAsync($"/api/owners/{owner.Id}", OwnerChanges(), Cancellation),
        };
        await WaitUntilBlockedAsync(pending, dbContext);
        await deletion.CommitAsync(Cancellation);

        await AssertConflictAsync(await pending);
        Assert.Equal(owner with { IsDeleted = true }, await GetOwnerAsync(admin, owner.Id));
        Assert.Equal((0, 0), await CountPetsAndAccountsAsync(owner.Id, login.Email!));
    }

    // BR-16: a pet that is being added when its owner is deleted is deleted with them.
    [Fact]
    public async Task Deleting_an_owner_waits_for_a_new_pet_in_progress_and_deletes_it_too()
    {
        using var admin = await fixedTime.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var pet = new Pet(
            owner.Id, "Rex", Species.Dog, "Beagle", Sex.Male, new DateOnly(2020, 5, 17), "Brown", new DateOnly(2026, 1, 1));
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = Database(scope);
        await using var creation = await dbContext.Database.BeginTransactionAsync(Cancellation);
        await dbContext.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Owners" WHERE "Id" = {owner.Id} FOR UPDATE""", Cancellation);
        dbContext.Pets.Add(pet);
        await dbContext.SaveChangesAsync(Cancellation);

        var pending = admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation);
        await WaitUntilBlockedAsync(pending, dbContext);
        await creation.CommitAsync(Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, (await pending).StatusCode);
        Assert.Equal(Now, await PetDeletedAtAsync(pet.Id));
    }

    [Fact]
    public async Task Two_parallel_deletions_delete_once()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        await CreatePetAsync(admin, owner.Id);

        var responses = await Task.WhenAll(
            admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation),
            admin.DeleteAsync($"/api/owners/{owner.Id}", Cancellation));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
    }

    // Random, because the database is shared by the whole run and the numbers must be unique.
    private static string RandomDigits() =>
        Random.Shared.NextInt64(1_000_000_000, 10_000_000_000).ToString(CultureInfo.InvariantCulture);

    private static CreatePetRequest NewPet(Guid ownerId) =>
        new(ownerId, $"Pet{Guid.NewGuid():N}", "Dog", "Beagle", "Male", "2020-05-17", "Brown", $"98{RandomDigits()}");

    private static UpdatePetRequest PetChanges() =>
        new("New Name", "Cat", "Siberian", "Female", "2019-01-02", "Grey", null);

    private static OwnerRequest OwnerChanges() => new("New Name", $"+1{RandomDigits()}", null);

    private static async Task<OwnerResponse> CreateOwnerAsync(HttpClient admin)
    {
        var response = await admin.PostAsJsonAsync(
            "/api/owners", new OwnerRequest($"Owner {Guid.NewGuid():N}", $"+1{RandomDigits()}", null), Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation))!;
    }

    private static async Task<PetResponse> CreatePetAsync(HttpClient admin, Guid ownerId)
    {
        var response = await admin.PostAsJsonAsync("/api/pets", NewPet(ownerId), Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PetResponse>(Cancellation))!;
    }

    private static async Task DeleteAsync(HttpClient admin, string path) =>
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(path, Cancellation)).StatusCode);

    private static async Task<OwnerResponse> GetOwnerAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<OwnerResponse>($"/api/owners/{id}", Cancellation))!;

    private static async Task<PetResponse> GetPetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PetResponse>($"/api/pets/{id}", Cancellation))!;

    private static async Task<List<T>> ListAsync<T>(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<List<T>>(path, Cancellation))!;

    private static async Task AssertReadableAsync(HttpClient staff, Guid[] appointmentIds, PetResponse pet)
    {
        foreach (var id in appointmentIds)
        {
            var appointment = (await staff.GetFromJsonAsync<AppointmentResponse>(
                $"/api/appointments/{id}", Cancellation))!;
            Assert.Equal((pet.Id, pet.Name), (appointment.PetId, appointment.PetName));
        }

        var listed = (await staff.GetFromJsonAsync<AppointmentListResponse>(
            $"/api/appointments?petId={pet.Id}", Cancellation))!;
        Assert.Equal(appointmentIds, listed.Items.Select(appointment => appointment.Id));
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        // Tells a refusal because of the deletion or an appointment from any other conflict.
        Assert.Matches("deleted", problem.GetProperty("detail").GetString());
    }

    private static AppDbContext Database(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<AppDbContext>();

    /// <summary>Returns when the request waits for a row that the transaction of this context has locked.</summary>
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

    /// <summary>A closed and a cancelled appointment of the pet, in the order in which they are listed.</summary>
    private async Task<Guid[]> CreatePastAppointmentsAsync(Guid petId)
    {
        var veterinarian = await api.CreateVeterinarianAsync();
        return
        [
            await api.CreateAppointmentAsync(AppointmentStatus.Closed, veterinarian, Now.AddDays(-2), petId: petId),
            await api.CreateAppointmentAsync(AppointmentStatus.Cancelled, veterinarian, Now.AddDays(-1), petId: petId),
        ];
    }

    private async Task<DateTimeOffset?> PetDeletedAtAsync(Guid petId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return await Database(scope).Pets.Where(pet => pet.Id == petId)
            .Select(pet => pet.DeletedAt)
            .SingleAsync(Cancellation);
    }

    private async Task<(int Pets, int Accounts)> CountPetsAndAccountsAsync(Guid ownerId, string email)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return (
            await Database(scope).Pets.CountAsync(pet => pet.OwnerId == ownerId, Cancellation),
            await Database(scope).Users.CountAsync(user => user.Email == email, Cancellation));
    }
}
