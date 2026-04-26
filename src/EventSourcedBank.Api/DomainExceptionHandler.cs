using EventSourcedBank.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace EventSourcedBank.Api;

/// <summary>
/// Maps domain exceptions to meaningful HTTP responses.
/// DomainException = 400 Bad Request (business rule violated).
/// Everything else = 500 (let ASP.NET log it).
/// </summary>
public class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainEx) return false;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        await httpContext.Response.WriteAsJsonAsync(new
        {
            type = "DomainException",
            title = "Business rule violation",
            detail = domainEx.Message
        }, cancellationToken);
        return true;
    }
}
