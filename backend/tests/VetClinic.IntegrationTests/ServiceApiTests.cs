using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Domain.Users;
using VetClinic.WebApi.Endpoints;

namespace VetClinic.IntegrationTests;

public class ServiceApiTests(ApiFixture api)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Created_service_is_active_and_returned_by_a_following_get()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var code = NewCode();

        var response = await admin.PostAsJsonAsync(
            "/api/services",
            new ServiceRequest($" {code.ToLowerInvariant()} ", " Rabies ", "Vaccination", 15, 25.50m),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
        Assert.Equal(new ServiceResponse(created.Id, code, "Rabies", "Vaccination", 15, 25.50m, true), created);
        Assert.Equal($"/api/services/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    [Theory]
    [InlineData("code", "null")]
    [InlineData("code", "\"  \"")]
    [InlineData("name", "null")]
    [InlineData("name", "\" \"")]
    [InlineData("category", "null")]
    [InlineData("category", "\"Grooming\"")]
    [InlineData("category", "\"1\"")]
    [InlineData("category", "\"surgery\"")]
    [InlineData("durationMinutes", "null")]
    [InlineData("durationMinutes", "0")]
    [InlineData("durationMinutes", "-30")]
    [InlineData("price", "null")]
    [InlineData("price", "-0.01")]
    [InlineData("price", "10.005")]
    [InlineData("price", "0.001")]
    [InlineData("price", "10000000000")]
    public async Task Missing_or_invalid_field_returns_400_naming_it_on_create_and_update(string field, string value)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, ValidRequest());
        // Written as JSON, so that numbers reach the API exactly as they are given here.
        var request = JsonSerializer.SerializeToNode(ValidRequest(), JsonSerializerOptions.Web)!.AsObject();
        request[field] = JsonNode.Parse(value);

        var create = await admin.PostAsJsonAsync("/api/services", request, Cancellation);
        var update = await admin.PutAsJsonAsync($"/api/services/{existing.Id}", request, Cancellation);

        await AssertFieldErrorAsync(create, field);
        await AssertFieldErrorAsync(update, field);
        Assert.Equal(existing, await GetAsync(admin, existing.Id));
        Assert.DoesNotContain(await ListAsync(admin), item => item.Code == (string?)request["code"]);
    }

    [Theory]
    [InlineData("code", 50, HttpStatusCode.Created)]
    [InlineData("code", 51, HttpStatusCode.BadRequest)]
    [InlineData("name", 200, HttpStatusCode.Created)]
    [InlineData("name", 201, HttpStatusCode.BadRequest)]
    public async Task Text_is_accepted_up_to_its_maximum_length(string field, int length, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = JsonSerializer.SerializeToNode(ValidRequest(), JsonSerializerOptions.Web)!.AsObject();
        // Starts with a random text, because the code must be unique.
        request[field] = Guid.NewGuid().ToString("N").PadRight(length, 'x');

        var response = await admin.PostAsJsonAsync("/api/services", request, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("10.500")]
    [InlineData("9999999999.99")]
    public async Task Price_from_zero_with_up_to_two_decimals_is_stored_exactly(string price)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = JsonSerializer.SerializeToNode(ValidRequest(), JsonSerializerOptions.Web)!.AsObject();
        request["price"] = JsonNode.Parse(price);

        var response = await admin.PostAsJsonAsync("/api/services", request, Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
        Assert.Equal((decimal)request["price"]!, (await GetAsync(admin, created.Id)).Price);
    }

    // A12
    [Fact]
    public async Task Code_of_another_service_returns_409_and_creates_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var active = await CreateAsync(admin, ValidRequest());
        var inactive = await CreateAsync(admin, ValidRequest());
        await SetActiveAsync(admin, inactive.Id, false);

        foreach (var taken in new[] { active.Code, $" {active.Code.ToLowerInvariant()} ", inactive.Code })
        {
            var response = await admin.PostAsJsonAsync(
                "/api/services", ValidRequest() with { Code = taken }, Cancellation);

            await AssertProblemAsync(response, HttpStatusCode.Conflict);
        }

        var stored = await ListAsync(admin);
        Assert.Single(stored, item => item.Code == active.Code);
        Assert.Single(stored, item => item.Code == inactive.Code);
    }

    [Fact]
    public async Task Simultaneous_requests_with_one_code_create_one_service()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsJsonAsync("/api/services", request, Cancellation)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await ListAsync(admin), item => item.Code == request.Code);
    }

    [Fact]
    public async Task Updated_fields_are_returned_by_a_following_get_and_the_active_flag_stays()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest());
        await SetActiveAsync(admin, created.Id, false);
        var changes = new ServiceRequest(NewCode(), "Ultrasound", "Diagnostics", 45, 80.25m);

        var response = await admin.PutAsJsonAsync($"/api/services/{created.Id}", changes, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new ServiceResponse(created.Id, changes.Code!, "Ultrasound", "Diagnostics", 45, 80.25m, false);
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation));
        Assert.Equal(expected, await GetAsync(admin, created.Id));
    }

    // A12
    [Fact]
    public async Task Changing_the_code_to_one_already_in_use_returns_409_and_changes_nothing()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var other = await CreateAsync(admin, ValidRequest());
        var created = await CreateAsync(admin, ValidRequest());

        var response = await admin.PutAsJsonAsync(
            $"/api/services/{created.Id}", ValidRequest() with { Code = other.Code, Name = "New Name" }, Cancellation);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(created, await GetAsync(admin, created.Id));
    }

    [Fact]
    public async Task Saving_a_service_with_its_own_unchanged_code_succeeds()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var request = ValidRequest();
        var created = await CreateAsync(admin, request);

        var response = await admin.PutAsJsonAsync(
            $"/api/services/{created.Id}", request with { Name = "New Name" }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created with { Name = "New Name" }, await GetAsync(admin, created.Id));
    }

    // BR-17
    [Fact]
    public async Task Deactivated_service_leaves_the_active_list_stays_readable_and_can_be_reactivated()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest());
        var inactive = created with { IsActive = false };
        Assert.Contains(created, await ListAsync(admin, "?active=true"));

        Assert.Equal(inactive, await SetActiveAsync(admin, created.Id, false));

        Assert.DoesNotContain(await ListAsync(admin, "?active=true"), item => item.Id == created.Id);
        Assert.Contains(inactive, await ListAsync(admin, "?active=false"));
        Assert.Contains(inactive, await ListAsync(admin));
        Assert.Equal(inactive, await GetAsync(admin, created.Id));
        // Asking again for the same state is not an error.
        Assert.Equal(inactive, await SetActiveAsync(admin, created.Id, false));

        Assert.Equal(created, await SetActiveAsync(admin, created.Id, true));

        Assert.Contains(created, await ListAsync(admin, "?active=true"));
        Assert.DoesNotContain(await ListAsync(admin, "?active=false"), item => item.Id == created.Id);
    }

    // BR-17
    [Fact]
    public async Task No_delete_route_exists()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var created = await CreateAsync(admin, ValidRequest());

        var response = await admin.DeleteAsync($"/api/services/{created.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(created, await GetAsync(admin, created.Id));
        var methods = api.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/')
                .StartsWith("api/services", StringComparison.Ordinal))
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods)
            .ToList();
        Assert.NotEmpty(methods);
        Assert.DoesNotContain("DELETE", methods);
    }

    [Fact]
    public async Task Unknown_service_returns_404()
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var path = $"/api/services/{Guid.NewGuid()}";

        await AssertProblemAsync(await admin.GetAsync(path, Cancellation), HttpStatusCode.NotFound);
        await AssertProblemAsync(
            await admin.PutAsJsonAsync(path, ValidRequest(), Cancellation), HttpStatusCode.NotFound);
        await AssertProblemAsync(
            await admin.PostAsync($"{path}/activate", null, Cancellation), HttpStatusCode.NotFound);
        await AssertProblemAsync(
            await admin.PostAsync($"{path}/deactivate", null, Cancellation), HttpStatusCode.NotFound);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Veterinarian, HttpStatusCode.Forbidden)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_an_administrator_may_change_services(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var active = await CreateAsync(admin, ValidRequest());
        var inactive = await CreateAsync(admin, ValidRequest());
        inactive = await SetActiveAsync(admin, inactive.Id, false);
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();
        var request = ValidRequest();

        var create = await client.PostAsJsonAsync("/api/services", request, Cancellation);
        var update = await client.PutAsJsonAsync($"/api/services/{active.Id}", request, Cancellation);
        var deactivate = await client.PostAsync($"/api/services/{active.Id}/deactivate", null, Cancellation);
        var activate = await client.PostAsync($"/api/services/{inactive.Id}/activate", null, Cancellation);

        Assert.All([create, update, deactivate, activate], response => Assert.Equal(expected, response.StatusCode));
        Assert.Equal(active, await GetAsync(admin, active.Id));
        Assert.Equal(inactive, await GetAsync(admin, inactive.Id));
        Assert.DoesNotContain(await ListAsync(admin), item => item.Code == request.Code);
    }

    // BR-18
    [Theory]
    [InlineData(Role.Administrator, HttpStatusCode.OK)]
    [InlineData(Role.Veterinarian, HttpStatusCode.OK)]
    [InlineData(Role.PetOwner, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Services_are_read_by_staff_only(Role? role, HttpStatusCode expected)
    {
        using var admin = await api.CreateClientAsync(Role.Administrator);
        var existing = await CreateAsync(admin, ValidRequest());
        using var client = role is { } signedIn ? await api.CreateClientAsync(signedIn) : api.CreateClient();

        var list = await client.GetAsync("/api/services", Cancellation);
        var get = await client.GetAsync($"/api/services/{existing.Id}", Cancellation);

        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, get.StatusCode);
    }

    // Random, because the database is shared by the whole run and the code must be unique.
    private static string NewCode() => $"srv-{Guid.NewGuid():N}".ToUpperInvariant();

    private static ServiceRequest ValidRequest() => new(NewCode(), "Check-up", "Examination", 30, 50m);

    private static async Task<ServiceResponse> CreateAsync(HttpClient admin, ServiceRequest request)
    {
        var response = await admin.PostAsJsonAsync("/api/services", request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
    }

    private static async Task<ServiceResponse> SetActiveAsync(HttpClient admin, Guid id, bool active)
    {
        var action = active ? "activate" : "deactivate";
        var response = await admin.PostAsync($"/api/services/{id}/{action}", null, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceResponse>(Cancellation))!;
    }

    private static async Task<ServiceResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<ServiceResponse>($"/api/services/{id}", Cancellation))!;

    private static async Task<List<ServiceResponse>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<ServiceResponse>>($"/api/services{query}", Cancellation))!;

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
}
