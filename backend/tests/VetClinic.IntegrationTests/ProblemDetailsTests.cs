using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using VetClinic.Application.Errors;
using VetClinic.Domain.Users;

namespace VetClinic.IntegrationTests;

public class ProblemDetailsTests(ApiFixture api)
{
    private const string SecretText = "internal-detail-that-must-not-leak";

    [Theory]
    [InlineData("conflict", HttpStatusCode.Conflict)]
    [InlineData("not-found", HttpStatusCode.NotFound)]
    [InlineData("forbidden", HttpStatusCode.Forbidden)]
    public async Task Unhandled_application_error_returns_its_status_as_problem_details(string path, HttpStatusCode expected)
    {
        var problem = await GetProblemAsync($"/test/{path}", expected);

        Assert.Equal($"Test {path}.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Unhandled_validation_error_returns_400_with_the_field_errors()
    {
        var problem = await GetProblemAsync("/test/validation", HttpStatusCode.BadRequest);

        Assert.Equal("Name is required.", problem.GetProperty("errors").GetProperty("name")[0].GetString());
    }

    [Fact]
    public async Task Unreadable_request_returns_400_as_problem_details()
    {
        await GetProblemAsync("/test/bad-request", HttpStatusCode.BadRequest);
    }

    // Test routes and unknown routes need a signed-in user, so these requests carry a token.
    [Theory]
    [InlineData("/test/status/401", HttpStatusCode.Unauthorized)]
    [InlineData("/test/status/403", HttpStatusCode.Forbidden)]
    [InlineData("/api/no-such-route", HttpStatusCode.NotFound)]
    public async Task Error_status_without_a_body_returns_problem_details(string path, HttpStatusCode expected)
    {
        await GetProblemAsync(path, expected);
    }

    [Fact]
    public async Task Unexpected_error_returns_500_without_the_exception_details()
    {
        var problem = await GetProblemAsync("/test/unexpected", HttpStatusCode.InternalServerError);

        Assert.DoesNotContain(SecretText, problem.GetRawText());
        Assert.False(problem.TryGetProperty("exception", out _));
    }

    private async Task<JsonElement> GetProblemAsync(string path, HttpStatusCode expected)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = api.Factory.WithWebHostBuilder(builder => builder
            .ConfigureServices(services => services.AddSingleton<IStartupFilter, FailingRoutes>()));
        using var client = await api.SignedInAsync(factory.CreateClient(), ApiFixture.SeededEmail(Role.Administrator));

        var response = await client.GetAsync(path, cancellationToken);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal((int)expected, document.RootElement.GetProperty("status").GetInt32());
        return document.RootElement.Clone();
    }

    /// <summary>Test-only routes behind the application's own error handling.</summary>
    private sealed class FailingRoutes : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Run(context =>
            {
                switch (context.Request.Path.Value)
                {
                    case "/test/conflict":
                        throw new ConflictException("Test conflict.");
                    case "/test/not-found":
                        throw new NotFoundException("Test not-found.");
                    case "/test/forbidden":
                        throw new ForbiddenException("Test forbidden.");
                    case "/test/validation":
                        throw new ValidationException(new Dictionary<string, string[]> { ["name"] = ["Name is required."] });
                    case "/test/bad-request":
                        throw new BadHttpRequestException(SecretText);
                    case "/test/unexpected":
                        throw new InvalidOperationException(SecretText);
                    case "/test/status/401":
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        break;
                    case "/test/status/403":
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        break;
                    default:
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        break;
                }

                return Task.CompletedTask;
            });
        };
    }
}
