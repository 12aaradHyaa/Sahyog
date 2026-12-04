using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Common;

/// <summary>
/// Turns exceptions into consistent JSON error responses (RFC 7807 "problem details").
/// Business-rule messages are shown to users; unexpected errors are logged and replaced
/// with a generic message so internal details never leak.
/// </summary>
public class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // Pick the HTTP status code and the message to show for each kind of error
        var (status, title) = exception switch
        {
            BusinessRuleException e => (e.IsConflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest, e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
                "Someone else changed this at the same time. Please refresh and try again."),
            DbUpdateException e when IsUniqueViolation(e) => (StatusCodes.Status409Conflict,
                "This already exists. Please refresh and try again."),
            _ => (StatusCodes.Status500InternalServerError, "Something went wrong on our side. Please try again."),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title },
        });
    }

    // SQL Server error 2601/2627 = duplicate key in a unique index.
    private static bool IsUniqueViolation(DbUpdateException e) =>
        e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
