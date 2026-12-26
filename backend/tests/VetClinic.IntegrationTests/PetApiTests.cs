using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class PetApiTests(ApiFixture api)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Created_pet_is_stored_for_its_owner_and_returned()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var chip = NewChipNumber();

        var response = await admin.PostAsJsonAsync(
            "/api/pets",
            new CreatePetRequest(
                owner.Id, " Rex ", "Dog", " Beagle ", "Male", "2020-05-17", " Brown ",
                $" {chip[..3]} {chip[3..8]}-{chip[8..]} "),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PetResponse>(Cancellation))!;
        Assert.Equal(
            new PetResponse(
                created.Id, owner.Id, owner.FullName, "Rex", "Dog", "Beagle", "Male",
                new DateOnly(2020, 5, 17), "Brown", chip),
            created);
        Assert.Equal($"/api/pets/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    [Theory]
    [InlineData("name", null)]
    [InlineData("name", "  ")]
    [InlineData("species", null)]
    [InlineData("species", "Bird")]
    [InlineData("species", "1")]
    [InlineData("species", "dog")]
    [InlineData("breed", " ")]
    [InlineData("sex", null)]
    [InlineData("sex", "Male,Female")]
    [InlineData("dateOfBirth", null)]
    [InlineData("dateOfBirth", "")]
    [InlineData("dateOfBirth", "2020-02-30")]
    [InlineData("dateOfBirth", "17.05.2020")]
    [InlineData("coloring", null)]
    [InlineData("chipNumber", "123456789012345678901234567890123")]
    public async Task Missing_or_invalid_field_returns_400_naming_it_on_create_and_update(string field, string? value)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var existing = await CreateAsync(admin, ValidRequest(owner.Id));
        var valid = ValidRequest(owner.Id);
        var request = field switch
        {
            "name" => valid with { Name = value },
            "species" => valid with { Species = value },
            "breed" => valid with { Breed = value },
            "sex" => valid with { Sex = value },
            "dateOfBirth" => valid with { DateOfBirth = value },
            "coloring" => valid with { Coloring = value },
            _ => valid with { ChipNumber = value },
        };

        var create = await admin.PostAsJsonAsync("/api/pets", request, Cancellation);
        var update = await admin.PutAsJsonAsync($"/api/pets/{existing.Id}", Changes(request), Cancellation);

        await AssertFieldErrorAsync(create, field);
        await AssertFieldErrorAsync(update, field);
        Assert.Equal([existing], await PetsOfAsync(admin, owner.Id));
    }

    // BR-21. 20:00 UTC on 7 January is already 01:00 on 8 January in Tashkent.
    [Fact]
    public async Task Date_of_birth_after_today_in_the_clinic_time_zone_returns_400_and_today_is_accepted()
    {
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<TimeProvider>(
                new FixedClock(new DateTimeOffset(2030, 1, 7, 20, 0, 0, TimeSpan.Zero)))));
        using var signedIn = await api.CreateClientAsync(Role.Administrator);
        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        var owner = await CreateOwnerAsync(admin);
        var today = ValidRequest(owner.Id) with { DateOfBirth = "2030-01-08" };
        var tomorrow = today with { DateOfBirth = "2030-01-09" };

        var existing = await CreateAsync(admin, today);
        var create = await admin.PostAsJsonAsync("/api/pets", tomorrow, Cancellation);
        var update = await admin.PutAsJsonAsync($"/api/pets/{existing.Id}", Changes(tomorrow), Cancellation);

        await AssertFieldErrorAsync(create, "dateOfBirth");
        await AssertFieldErrorAsync(update, "dateOfBirth");
        Assert.Equal([existing], await PetsOfAsync(admin, owner.Id));
        var unchanged = await admin.PutAsJsonAsync($"/api/pets/{existing.Id}", Changes(today), Cancellation);
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
    }

    [Theory]
    [InlineData(200, HttpStatusCode.Created)]
    [InlineData(201, HttpStatusCode.BadRequest)]
    public async Task Name_is_accepted_up_to_200_characters(int length, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);

        var response = await admin.PostAsJsonAsync(
            "/api/pets", ValidRequest(owner.Id) with { Name = new string('n', length) }, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_or_unknown_owner_returns_400_and_creates_nothing(bool unknown)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest(unknown ? Guid.NewGuid() : null) with { ChipNumber = NewChipNumber() };

        var response = await admin.PostAsJsonAsync("/api/pets", request, Cancellation);

        await AssertFieldErrorAsync(response, "ownerId");
        Assert.Equal(0, await CountPetsAsync(request.ChipNumber!));
    }

    // BR-14
    [Fact]
    public async Task Chip_number_of_another_active_pet_returns_409_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var other = await CreateOwnerAsync(admin);
        var chip = $"ab{NewChipNumber()}";
        await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = chip });

        var response = await admin.PostAsJsonAsync(
            "/api/pets", ValidRequest(other.Id) with { ChipNumber = $" AB {chip[2..]}" }, Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Empty(await PetsOfAsync(admin, other.Id));
    }

    // BR-14
    [Fact]
    public async Task Two_pets_without_a_chip_number_are_allowed()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);

        var first = await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = null });
        var second = await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = "  " });

        Assert.Null(first.ChipNumber);
        Assert.Null(second.ChipNumber);
        Assert.Equal(2, (await PetsOfAsync(admin, owner.Id)).Count);
    }

    // BR-14
    [Fact]
    public async Task Chip_number_of_a_deleted_pet_can_be_used_again()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var chip = NewChipNumber();
        var deleted = await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = chip });
        await MarkDeletedAsync(deleted.Id);

        var response = await admin.PostAsJsonAsync(
            "/api/pets", ValidRequest(owner.Id) with { ChipNumber = chip }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, await CountPetsAsync(chip));
    }

    [Fact]
    public async Task Simultaneous_requests_with_one_chip_number_create_one_pet()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var request = ValidRequest(owner.Id) with { ChipNumber = NewChipNumber() };

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsJsonAsync("/api/pets", request, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await CountPetsAsync(request.ChipNumber!));
    }

    [Fact]
    public async Task Updated_fields_are_returned_by_a_following_get_and_the_owner_stays()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var other = await CreateOwnerAsync(admin);
        var created = await CreateAsync(admin, ValidRequest(owner.Id));
        var chip = NewChipNumber();

        // A18: an owner ID in the body is not part of an update and has no effect.
        var response = await admin.PutAsJsonAsync(
            $"/api/pets/{created.Id}",
            new CreatePetRequest(
                other.Id, "Murka", "Cat", "Siberian", "Female", "2019-01-02", "Grey", chip),
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = created with
        {
            Name = "Murka",
            Species = "Cat",
            Breed = "Siberian",
            Sex = "Female",
            DateOfBirth = new DateOnly(2019, 1, 2),
            Coloring = "Grey",
            ChipNumber = chip,
        };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<PetResponse>(Cancellation));
        Assert.Equal(expected, await GetAsync(admin, created.Id));
        Assert.Empty(await PetsOfAsync(admin, other.Id));
    }

    // BR-14
    [Fact]
    public async Task Changing_the_chip_number_to_another_active_pets_returns_409_and_changes_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var other = await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = NewChipNumber() });
        var created = await CreateAsync(admin, ValidRequest(owner.Id) with { ChipNumber = NewChipNumber() });

        var response = await admin.PutAsJsonAsync(
            $"/api/pets/{created.Id}",
            Changes(ValidRequest(owner.Id) with { Name = "New Name", ChipNumber = other.ChipNumber }),
            Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Saving_a_pet_with_its_own_unchanged_chip_number_succeeds()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var request = ValidRequest(owner.Id) with { ChipNumber = NewChipNumber() };
        var created = await CreateAsync(admin, request);

        var response = await admin.PutAsJsonAsync(
            $"/api/pets/{created.Id}", Changes(request with { Name = "New Name" }), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created with { Name = "New Name" }, await GetAsync(admin, created.Id));
    }

    // AC-10
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Search_finds_a_pet_by_part_of_the_name_ignoring_case_and_by_chip_number(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var marker = Guid.NewGuid().ToString("N");
        var chip = NewChipNumber();
        var pet = await CreateAsync(
            admin, ValidRequest(owner.Id) with { Name = $"Барсик {marker}", ChipNumber = chip });
        var other = await CreateAsync(admin, ValidRequest(owner.Id));
        using var client = await api.CreateClientAsync(role);

        Assert.Equal([pet], await SearchAsync(client, marker[5..25].ToUpperInvariant()));
        Assert.Equal([pet], await SearchAsync(client, $"арСИК {marker}"));
        Assert.Equal([pet], await SearchAsync(client, chip));
        Assert.Equal([pet], await SearchAsync(client, $" {chip[..5]} {chip[5..]} "));
        Assert.Equal(pet, await GetAsync(client, pet.Id));
        var all = await SearchAsync(client, "");
        Assert.Contains(pet, all);
        Assert.Contains(other, all);
    }

    // A8: the whole chip number must match, and the characters of a pattern have no special meaning.
    [Fact]
    public async Task Search_does_not_match_part_of_a_chip_number_or_read_wildcards()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var marker = Guid.NewGuid().ToString("N");
        var chip = NewChipNumber();
        await CreateAsync(admin, ValidRequest(owner.Id) with { Name = $"Rex {marker}", ChipNumber = chip });

        Assert.Empty(await SearchAsync(admin, chip[..^1]));
        Assert.Empty(await SearchAsync(admin, chip[1..]));
        Assert.Empty(await SearchAsync(admin, $"Rex%{marker}"));
        Assert.Empty(await SearchAsync(admin, $"Re_ {marker}"));
    }

    [Fact]
    public async Task Pets_of_an_owner_are_listed_by_name_without_those_of_others()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var other = await CreateOwnerAsync(admin);
        var second = await CreateAsync(admin, ValidRequest(owner.Id) with { Name = "Zoe" });
        var first = await CreateAsync(admin, ValidRequest(owner.Id) with { Name = "Abby" });
        await CreateAsync(admin, ValidRequest(other.Id));

        Assert.Equal([first, second], await PetsOfAsync(admin, owner.Id));
    }

    [Fact]
    public async Task Unknown_pet_returns_404_on_get_and_update()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var path = $"/api/pets/{Guid.NewGuid()}";

        var get = await admin.GetAsync(path, Cancellation);
        var put = await admin.PutAsJsonAsync(path, Changes(ValidRequest(null)), Cancellation);

        await AssertProblemAsync(get, HttpStatusCode.NotFound);
        await AssertProblemAsync(put, HttpStatusCode.NotFound);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_change_pets(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var existing = await CreateAsync(admin, ValidRequest(owner.Id));
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();
        var request = ValidRequest(owner.Id) with { Name = "Intruder" };

        var create = await client.PostAsJsonAsync("/api/pets", request, Cancellation);
        var update = await client.PutAsJsonAsync($"/api/pets/{existing.Id}", Changes(request), Cancellation);

        Assert.Equal(expected, create.StatusCode);
        Assert.Equal(expected, update.StatusCode);
        Assert.Equal([existing], await PetsOfAsync(admin, owner.Id));
    }

    // BR-18
    [Theory]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Pets_are_read_by_staff_only(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateOwnerAsync(admin);
        var existing = await CreateAsync(admin, ValidRequest(owner.Id));
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var list = await client.GetAsync("/api/pets", Cancellation);
        var get = await client.GetAsync($"/api/pets/{existing.Id}", Cancellation);

        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, get.StatusCode);
    }

    // Random, because the database is shared by the whole run and the number must be unique.
    private static string NewChipNumber() =>
        Random.Shared.NextInt64(100_000_000_000_000, 1_000_000_000_000_000).ToString(CultureInfo.InvariantCulture);

    private static CreatePetRequest ValidRequest(Guid? ownerId) =>
        new(ownerId, "Rex", "Dog", "Beagle", "Male", "2020-05-17", "Brown", null);

    private static UpdatePetRequest Changes(CreatePetRequest request) => new(
        request.Name,
        request.Species,
        request.Breed,
        request.Sex,
        request.DateOfBirth,
        request.Coloring,
        request.ChipNumber);

    private static async Task<OwnerResponse> CreateOwnerAsync(HttpClient admin)
    {
        var phone = "+1" + Random.Shared.NextInt64(1_000_000_000, 10_000_000_000).ToString(CultureInfo.InvariantCulture);
        var response = await admin.PostAsJsonAsync(
            "/api/owners", new OwnerRequest($"Owner {phone}", phone, null), Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation))!;
    }

    private static async Task<PetResponse> CreateAsync(HttpClient admin, CreatePetRequest request)
    {
        var response = await admin.PostAsJsonAsync("/api/pets", request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PetResponse>(Cancellation))!;
    }

    private static async Task<PetResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PetResponse>($"/api/pets/{id}", Cancellation))!;

    private static async Task<List<PetResponse>> SearchAsync(HttpClient client, string search) =>
        (await client.GetFromJsonAsync<List<PetResponse>>(
            $"/api/pets?search={Uri.EscapeDataString(search)}", Cancellation))!;

    private static async Task<List<PetResponse>> PetsOfAsync(HttpClient client, Guid ownerId) =>
        (await client.GetFromJsonAsync<List<PetResponse>>($"/api/pets?ownerId={ownerId}", Cancellation))!;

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

    private async Task<int> CountPetsAsync(string chipNumber)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Pets.CountAsync(pet => pet.ChipNumber == chipNumber, Cancellation);
    }

    // Deletion itself comes with increment 13.
    private async Task MarkDeletedAsync(Guid petId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Pets.Where(pet => pet.Id == petId)
            .ExecuteUpdateAsync(set => set.SetProperty(pet => pet.DeletedAt, DateTimeOffset.UnixEpoch), Cancellation);
    }
}
