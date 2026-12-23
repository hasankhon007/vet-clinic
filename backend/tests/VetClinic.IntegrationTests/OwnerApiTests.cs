using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class OwnerApiTests(ApiFixture api)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // BR-13
    [Fact]
    public async Task Phone_with_spaces_and_dashes_is_stored_as_plus_and_digits()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var phone = NewPhone();
        var typed = $" {phone[..2]} ({phone[2..4]}) {phone[4..7]}-{phone[7..]} ";

        var response = await admin.PostAsJsonAsync(
            "/api/owners", new OwnerRequest("  Ann Lee ", typed, " ann@example.com "), Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation))!;
        Assert.Equal(new OwnerResponse(created.Id, "Ann Lee", phone, "ann@example.com", null), created);
        Assert.Equal($"/api/owners/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(created, await GetAsync(admin, created.Id));
        Assert.Equal(1, await CountOwnersAsync(phone));
    }

    [Theory]
    [InlineData("phone", null)]
    [InlineData("phone", "  ")]
    [InlineData("phone", "998901234567")]
    [InlineData("phone", "+1234567")]
    [InlineData("phone", "+1234567890123456")]
    [InlineData("phone", "+99890abc4567")]
    [InlineData("fullName", null)]
    [InlineData("fullName", "   ")]
    [InlineData("email", "not-an-address")]
    [InlineData("email", "Name <name@test.local>")]
    public async Task Missing_or_invalid_field_returns_400_naming_it_on_create_and_update(string field, string? value)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin);
        var valid = ValidRequest();
        var request = field switch
        {
            "phone" => valid with { Phone = value },
            "fullName" => valid with { FullName = value },
            _ => valid with { Email = value },
        };

        var create = await admin.PostAsJsonAsync("/api/owners", request, Cancellation);
        var update = await admin.PutAsJsonAsync($"/api/owners/{existing.Id}", request, Cancellation);

        await AssertFieldErrorAsync(create, field);
        await AssertFieldErrorAsync(update, field);
        Assert.Equal(existing, await GetAsync(admin, existing.Id));
    }

    [Theory]
    [InlineData(200, HttpStatusCode.Created)]
    [InlineData(201, HttpStatusCode.BadRequest)]
    public async Task Full_name_is_accepted_up_to_200_characters(int length, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);

        var response = await admin.PostAsJsonAsync(
            "/api/owners", ValidRequest() with { FullName = new string('n', length) }, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    // BR-13
    [Fact]
    public async Task Phone_of_another_active_owner_returns_409_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin);
        var sameNumber = $"{existing.Phone[..4]} {existing.Phone[4..]}";

        var response = await admin.PostAsJsonAsync(
            "/api/owners", ValidRequest() with { Phone = sameNumber }, Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(1, await CountOwnersAsync(existing.Phone));
    }

    // BR-13
    [Fact]
    public async Task Phone_of_a_deleted_owner_can_be_used_again()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var deleted = await CreateAsync(admin);
        await MarkDeletedAsync(deleted.Id);

        var response = await admin.PostAsJsonAsync(
            "/api/owners", ValidRequest() with { Phone = deleted.Phone }, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, await CountOwnersAsync(deleted.Phone));
    }

    [Fact]
    public async Task Simultaneous_requests_with_one_phone_create_one_owner()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsJsonAsync("/api/owners", request, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await CountOwnersAsync(request.Phone!));
    }

    [Fact]
    public async Task Updated_name_phone_and_email_are_returned_by_a_following_get()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin);
        var phone = NewPhone();

        var response = await admin.PutAsJsonAsync(
            $"/api/owners/{created.Id}", new OwnerRequest("New Name", phone, "new@example.com"), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = created with { FullName = "New Name", Phone = phone, Email = "new@example.com" };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation));
        Assert.Equal(expected, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Changing_the_phone_to_another_active_owners_phone_returns_409_and_changes_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var other = await CreateAsync(admin);
        var created = await CreateAsync(admin);

        var response = await admin.PutAsJsonAsync(
            $"/api/owners/{created.Id}", new OwnerRequest("New Name", other.Phone, null), Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Saving_an_owner_with_their_own_unchanged_phone_succeeds()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin);

        var response = await admin.PutAsJsonAsync(
            $"/api/owners/{created.Id}", new OwnerRequest("New Name", created.Phone, null), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created with { FullName = "New Name", Email = null }, await GetAsync(admin, created.Id));
    }

    // AC-10
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Search_finds_an_owner_by_part_of_the_name_in_another_letter_case_and_by_phone(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var marker = Guid.NewGuid().ToString("N");
        var owner = await CreateAsync(admin, ValidRequest() with { FullName = $"Dilnoza {marker} Юсупова" });
        var other = await CreateAsync(admin);
        using var client = await api.CreateClientAsync(role);

        Assert.Equal([owner], await SearchAsync(client, marker[5..25].ToUpperInvariant()));
        Assert.Equal([owner], await SearchAsync(client, $"{marker} юсУП"));
        Assert.Equal([owner], await SearchAsync(client, owner.Phone));
        Assert.Equal([owner], await SearchAsync(client, $" {owner.Phone[..4]} {owner.Phone[4..]} "));
        Assert.Equal(owner, await GetAsync(client, owner.Id));
        Assert.Contains(other, await SearchAsync(client, ""));
    }

    // A8: the whole number must match, and the characters of a pattern have no special meaning.
    [Fact]
    public async Task Search_does_not_match_part_of_a_phone_or_read_wildcards()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var marker = Guid.NewGuid().ToString("N");
        var owner = await CreateAsync(admin, ValidRequest() with { FullName = $"Ann {marker}" });

        Assert.Empty(await SearchAsync(admin, owner.Phone[..^1]));
        Assert.Empty(await SearchAsync(admin, owner.Phone[1..]));
        Assert.Empty(await SearchAsync(admin, $"Ann%{marker}"));
        Assert.Empty(await SearchAsync(admin, $"An_ {marker}"));
        Assert.Empty(await SearchAsync(admin, $"Ann\\ {marker}"));
    }

    [Fact]
    public async Task Unknown_owner_returns_404_on_get_update_and_login()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var path = $"/api/owners/{Guid.NewGuid()}";

        var get = await admin.GetAsync(path, Cancellation);
        var put = await admin.PutAsJsonAsync(path, ValidRequest(), Cancellation);
        var login = await admin.PostAsJsonAsync($"{path}/login", ValidLogin(), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
    }

    // A1
    [Fact]
    public async Task Created_login_signs_in_as_a_pet_owner()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateAsync(admin);
        var login = ValidLogin();

        var response = await admin.PostAsJsonAsync(
            $"/api/owners/{owner.Id}/login",
            login with { Email = $" {login.Email!.ToUpperInvariant()} " },
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = owner with { LoginEmail = login.Email };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation));
        Assert.Equal(expected, await GetAsync(admin, owner.Id));

        using var client = await api.SignedInAsync(api.CreateClient(), login.Email);
        var me = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation);
        Assert.Equal("PetOwner", me!.Role);
        Assert.Null(me.EmployeeId);
    }

    [Theory]
    [InlineData(Role.Veterinarian)]
    [InlineData(Role.PetOwner)]
    public async Task Login_with_an_email_of_any_account_returns_409_and_creates_nothing(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateAsync(admin);
        var existing = await api.CreateUserAsync(role);

        var response = await admin.PostAsJsonAsync(
            $"/api/owners/{owner.Id}/login",
            ValidLogin() with { Email = existing.Email.ToUpperInvariant() },
            Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(1, await CountAccountsAsync(existing.Email));
        Assert.Equal(owner, await GetAsync(admin, owner.Id));
    }

    [Fact]
    public async Task Second_login_for_an_owner_returns_409_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateAsync(admin);
        var first = ValidLogin();
        await admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", first, Cancellation);
        var second = ValidLogin();

        var response = await admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", second, Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(0, await CountAccountsAsync(second.Email!));
        Assert.Equal(first.Email, (await GetAsync(admin, owner.Id)).LoginEmail);
    }

    [Fact]
    public async Task Simultaneous_logins_for_one_owner_create_one_account()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateAsync(admin);
        var logins = Enumerable.Range(0, 5).Select(_ => ValidLogin()).ToList();

        var responses = await Task.WhenAll(logins
            .Select(login => admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", login, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        var accounts = 0;
        foreach (var login in logins)
        {
            accounts += await CountAccountsAsync(login.Email!);
        }

        Assert.Equal(1, accounts);
    }

    [Theory]
    [InlineData("email", null)]
    [InlineData("email", "not-an-address")]
    [InlineData("password", null)]
    [InlineData("password", "1234567")]
    public async Task Invalid_login_field_returns_400_naming_it(string field, string? value)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var owner = await CreateAsync(admin);
        var request = field == "email" ? ValidLogin() with { Email = value } : ValidLogin() with { Password = value };

        var response = await admin.PostAsJsonAsync($"/api/owners/{owner.Id}/login", request, Cancellation);

        await AssertFieldErrorAsync(response, field);
        Assert.Null((await GetAsync(admin, owner.Id)).LoginEmail);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_change_owners_and_create_logins(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin);
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();
        var request = ValidRequest();
        var login = ValidLogin();

        HttpResponseMessage[] responses =
        [
            await client.PostAsJsonAsync("/api/owners", request, Cancellation),
            await client.PutAsJsonAsync($"/api/owners/{existing.Id}", request, Cancellation),
            await client.PostAsJsonAsync($"/api/owners/{existing.Id}/login", login, Cancellation),
        ];

        Assert.All(responses, response => Assert.Equal(expected, response.StatusCode));
        Assert.Equal(0, await CountOwnersAsync(request.Phone!));
        Assert.Equal(0, await CountAccountsAsync(login.Email!));
        Assert.Equal(existing, await GetAsync(admin, existing.Id));
    }

    // BR-18
    [Theory]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Owners_are_read_by_staff_only(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin);
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var list = await client.GetAsync("/api/owners", Cancellation);
        var get = await client.GetAsync($"/api/owners/{existing.Id}", Cancellation);

        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, get.StatusCode);
    }

    // Random, because the database is shared by the whole run and the number must be unique.
    private static string NewPhone() =>
        "+1" + Random.Shared.NextInt64(1_000_000_000, 10_000_000_000).ToString(CultureInfo.InvariantCulture);

    private static OwnerRequest ValidRequest() => new("Test Owner", NewPhone(), "owner-contact@test.local");

    private CreateOwnerLoginRequest ValidLogin() => new($"{Guid.NewGuid():N}@test.local", api.Password);

    private static async Task<OwnerResponse> CreateAsync(HttpClient admin, OwnerRequest? request = null)
    {
        var response = await admin.PostAsJsonAsync("/api/owners", request ?? ValidRequest(), Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OwnerResponse>(Cancellation))!;
    }

    private static async Task<OwnerResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<OwnerResponse>($"/api/owners/{id}", Cancellation))!;

    private static async Task<List<OwnerResponse>> SearchAsync(HttpClient client, string search) =>
        (await client.GetFromJsonAsync<List<OwnerResponse>>(
            $"/api/owners?search={Uri.EscapeDataString(search)}", Cancellation))!;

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

    private async Task<int> CountOwnersAsync(string phone)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Owners.CountAsync(owner => owner.Phone == phone, Cancellation);
    }

    private async Task<int> CountAccountsAsync(string email)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Users.CountAsync(user => user.Email == User.NormalizeEmail(email), Cancellation);
    }

    // Deletion itself comes with increment 13.
    private async Task MarkDeletedAsync(Guid ownerId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Owners.Where(owner => owner.Id == ownerId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(owner => owner.DeletedAt, DateTimeOffset.UnixEpoch), Cancellation);
    }
}
