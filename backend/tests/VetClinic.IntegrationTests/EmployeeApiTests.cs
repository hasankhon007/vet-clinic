using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;
using VetClinic.Infrastructure.Persistence;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class EmployeeApiTests(ApiFixture api)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Veterinarian", "Surgery")]
    [InlineData("Administrator", null)]
    public async Task Created_employee_is_returned_and_can_sign_in_with_the_role(string role, string? specialization)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var email = NewEmail();

        var response = await admin.PostAsJsonAsync(
            "/api/employees",
            new CreateEmployeeRequest("  Dana Karimova ", role, specialization, $" {email.ToUpperInvariant()} ", api.Password),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<EmployeeResponse>(Cancellation);
        Assert.Equal(
            new EmployeeResponse(created!.Id, "Dana Karimova", role, specialization, email, IsActive: true), created);
        Assert.Equal($"/api/employees/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(created, await GetAsync(admin, created.Id));

        using var employee = await api.SignedInAsync(api.CreateClient(), email);
        var me = await employee.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Cancellation);
        Assert.Equal(role, me!.Role);
        Assert.Equal(created.Id, me.EmployeeId);
    }

    [Fact]
    public async Task Specialization_for_an_administrator_returns_400_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest() with { Role = "Administrator", Specialization = "Surgery" };

        var response = await admin.PostAsJsonAsync("/api/employees", request, Cancellation);

        await AssertFieldErrorAsync(response, "specialization");
        Assert.Equal(0, await CountAccountsAsync(request.Email!));
    }

    [Theory]
    [InlineData("fullName", null)]
    [InlineData("fullName", "   ")]
    [InlineData("role", null)]
    [InlineData("role", "PetOwner")]
    [InlineData("role", "1")]
    [InlineData("email", null)]
    [InlineData("email", "not-an-address")]
    [InlineData("email", "Name <name@test.local>")]
    [InlineData("password", null)]
    [InlineData("password", "1234567")]
    [InlineData("password", "        ")]
    public async Task Invalid_field_returns_400_naming_it(string field, string? value)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = field switch
        {
            "fullName" => ValidRequest() with { FullName = value },
            "role" => ValidRequest() with { Role = value },
            "email" => ValidRequest() with { Email = value },
            _ => ValidRequest() with { Password = value },
        };

        var response = await admin.PostAsJsonAsync("/api/employees", request, Cancellation);

        await AssertFieldErrorAsync(response, field);
    }

    [Theory]
    [InlineData(200, 200, 8, HttpStatusCode.Created)]
    [InlineData(201, 200, 8, HttpStatusCode.BadRequest)]
    [InlineData(200, 201, 8, HttpStatusCode.BadRequest)]
    [InlineData(200, 200, 7, HttpStatusCode.BadRequest)]
    public async Task Field_lengths_are_accepted_up_to_their_limits(
        int nameLength, int specializationLength, int passwordLength, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest() with
        {
            FullName = new string('n', nameLength),
            Specialization = new string('s', specializationLength),
            Password = new string('p', passwordLength),
        };

        var response = await admin.PostAsJsonAsync("/api/employees", request, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(254, HttpStatusCode.Created)]
    [InlineData(255, HttpStatusCode.BadRequest)]
    public async Task Email_is_accepted_up_to_254_characters(int length, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var start = $"{Guid.NewGuid():N}@";
        var email = start + string.Join('.', new string('a', 60), new string('b', 60), new string('c', 60), "d");
        email += new string('d', length - email.Length);

        var response = await admin.PostAsJsonAsync("/api/employees", ValidRequest() with { Email = email }, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(Role.Veterinarian)]
    [InlineData(Role.PetOwner)]
    public async Task Email_of_any_account_in_another_letter_case_returns_409_and_creates_nothing(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await api.CreateUserAsync(role);

        var response = await admin.PostAsJsonAsync(
            "/api/employees", ValidRequest() with { Email = existing.Email.ToUpperInvariant() }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(1, await CountAccountsAsync(existing.Email));
    }

    [Fact]
    public async Task Simultaneous_requests_with_one_email_create_one_employee()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsJsonAsync("/api/employees", request, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await CountAccountsAsync(request.Email!));
    }

    [Fact]
    public async Task Updated_name_and_specialization_are_returned_by_a_following_get()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest() with { Specialization = "Surgery" });

        var response = await admin.PutAsJsonAsync(
            $"/api/employees/{created.Id}", new UpdateEmployeeRequest("New Name", "Dentistry"), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = created with { FullName = "New Name", Specialization = "Dentistry" };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<EmployeeResponse>(Cancellation));
        Assert.Equal(expected, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Update_with_a_blank_specialization_removes_it()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest() with { Specialization = "Surgery" });

        await admin.PutAsJsonAsync(
            $"/api/employees/{created.Id}", new UpdateEmployeeRequest(created.FullName, "  "), Cancellation);

        Assert.Null((await GetAsync(admin, created.Id)).Specialization);
    }

    [Theory]
    [InlineData("New Name", "Surgery", "specialization")]
    [InlineData("  ", null, "fullName")]
    public async Task Rejected_update_of_an_administrator_returns_400_and_changes_nothing(
        string fullName, string? specialization, string field)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest() with { Role = "Administrator", Specialization = null });

        var response = await admin.PutAsJsonAsync(
            $"/api/employees/{created.Id}", new UpdateEmployeeRequest(fullName, specialization), Cancellation);

        await AssertFieldErrorAsync(response, field);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    // A17
    [Fact]
    public async Task Update_leaves_role_email_password_and_active_flag_unchanged()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest());

        var response = await admin.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                fullName = "New Name",
                role = "Administrator",
                email = NewEmail(),
                password = "another-password",
                isActive = false,
            },
            Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created with { FullName = "New Name" }, await GetAsync(admin, created.Id));
        // The old email and password still work.
        using var employee = await api.SignedInAsync(api.CreateClient(), created.Email);
    }

    [Fact]
    public async Task Unknown_employee_returns_404_on_get_and_update()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var path = $"/api/employees/{Guid.NewGuid()}";

        var get = await admin.GetAsync(path, Cancellation);
        var put = await admin.PutAsJsonAsync(path, new UpdateEmployeeRequest("New Name", null), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
    }

    [Fact]
    public async Task List_shows_who_is_active()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var active = await CreateAsync(admin, ValidRequest());
        var inactive = await CreateAsync(admin, ValidRequest());
        await DeactivateAsync(inactive.Id);

        var list = await admin.GetFromJsonAsync<List<EmployeeResponse>>("/api/employees", Cancellation);

        Assert.Contains(active, list!);
        Assert.Contains(inactive with { IsActive = false }, list!);
    }

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public async Task Staff_get_the_veterinarians_with_id_name_and_active_flag_only(Role role)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var veterinarian = await CreateAsync(admin, ValidRequest());
        var inactive = await CreateAsync(admin, ValidRequest());
        await DeactivateAsync(inactive.Id);
        var administrator = await CreateAsync(admin, ValidRequest() with { Role = "Administrator" });
        using var client = await api.CreateClientAsync(role);

        var list = await client.GetFromJsonAsync<List<JsonElement>>("/api/veterinarians", Cancellation);

        var byId = list!.ToDictionary(item => item.GetProperty("id").GetGuid());
        Assert.True(byId[veterinarian.Id].GetProperty("isActive").GetBoolean());
        Assert.False(byId[inactive.Id].GetProperty("isActive").GetBoolean());
        Assert.DoesNotContain(administrator.Id, byId.Keys);
        Assert.Equal(
            ["fullName", "id", "isActive"],
            byId[veterinarian.Id].EnumerateObject().Select(property => property.Name).Order());
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_manage_employees(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, ValidRequest());
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();
        var request = ValidRequest();

        HttpResponseMessage[] responses =
        [
            await client.GetAsync("/api/employees", Cancellation),
            await client.GetAsync($"/api/employees/{existing.Id}", Cancellation),
            await client.PostAsJsonAsync("/api/employees", request, Cancellation),
            await client.PutAsJsonAsync(
                $"/api/employees/{existing.Id}", new UpdateEmployeeRequest("Changed", null), Cancellation),
        ];

        Assert.All(responses, response => Assert.Equal(expected, response.StatusCode));
        Assert.Equal(0, await CountAccountsAsync(request.Email!));
        Assert.Equal(existing, await GetAsync(admin, existing.Id));
    }

    [Theory]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Veterinarian_list_is_for_staff_only(Role? role, HttpStatusCode expected)
    {
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var response = await client.GetAsync("/api/veterinarians", Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    // BR-20: employees are deactivated, not deleted.
    [Fact]
    public async Task There_is_no_way_to_delete_an_employee()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest());

        var response = await admin.DeleteAsync($"/api/employees/{created.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@test.local";

    private CreateEmployeeRequest ValidRequest() =>
        new("Test Person", "Veterinarian", null, NewEmail(), api.Password);

    private static async Task<EmployeeResponse> CreateAsync(HttpClient admin, CreateEmployeeRequest request)
    {
        var response = await admin.PostAsJsonAsync("/api/employees", request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeResponse>(Cancellation))!;
    }

    private static async Task<EmployeeResponse> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<EmployeeResponse>($"/api/employees/{id}", Cancellation))!;

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    private async Task<int> CountAccountsAsync(string email)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Users.CountAsync(user => user.Email == User.NormalizeEmail(email), Cancellation);
    }

    private async Task DeactivateAsync(Guid employeeId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Employees.Where(employee => employee.Id == employeeId)
            .ExecuteUpdateAsync(set => set.SetProperty(employee => employee.IsActive, false), Cancellation);
    }
}
