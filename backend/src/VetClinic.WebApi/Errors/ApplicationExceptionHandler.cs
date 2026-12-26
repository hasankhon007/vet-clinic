using Microsoft.AspNetCore.Diagnostics;
using VetClinic.Application.Errors;

namespace VetClinic.WebApi.Errors;

/// <summary>Turns expected errors into problem details. Anything else stays a 500 without details.</summary>
public sealed class ApplicationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var result = exception switch
        {
            ValidationException validation => Results.ValidationProblem(
                validation.Errors.ToDictionary(), detail: validation.Message),
            AuthenticationFailedException => Results.Problem(statusCode: StatusCodes.Status401Unauthorized, detail: exception.Message),
            NotFoundException => Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: exception.Message),
            ForbiddenException => Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: exception.Message),
            ConflictException => Results.Problem(statusCode: StatusCodes.Status409Conflict, detail: exception.Message),
            // Unreadable request body or parameter. Its message names internal types, so it is not returned.
            BadHttpRequestException badRequest => Results.Problem(statusCode: badRequest.StatusCode),
            _ => null,
        };

        if (result is null)
        {
            return false;
        }

        await result.ExecuteAsync(httpContext);
        return true;
    }
}
