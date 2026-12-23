using VetClinic.Infrastructure;
using VetClinic.WebApi.Errors;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Gives error responses that have no body, such as an unknown route, a problem details body.
app.UseStatusCodePages(context => Results
    .Problem(statusCode: context.HttpContext.Response.StatusCode)
    .ExecuteAsync(context.HttpContext));
app.UseExceptionHandler();

app.MapHealthChecks("/api/health");

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
}

app.Run();
