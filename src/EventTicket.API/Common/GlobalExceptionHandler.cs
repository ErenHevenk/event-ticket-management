using EventTicket.Application.Common.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ValidationException = FluentValidation.ValidationException;

namespace EventTicket.API.Common;

/// <summary>
/// Turns every exception that reaches the pipeline into a ProblemDetails response with a
/// status code that means something. One place decides these mappings, so a handler can
/// throw the exception that describes the situation and stay out of the HTTP business.
///
/// Nothing here leaks a stack trace or a database message to the caller: the detail comes
/// from exceptions this application raises deliberately, and everything else becomes a
/// plain 500 with the real error in the log.
/// </summary>
public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    /// <summary>The SQLSTATE PostgreSQL raises when a unique index rejects a row.</summary>
    private const string UniqueViolation = "23505";

    /// <summary>And the one it raises when a CHECK constraint rejects a row.</summary>
    private const string CheckViolation = "23514";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problemDetails = Map(exception);

        if (problemDetails.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}.",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogInformation("{Status} on {Method} {Path}: {Title}",
                problemDetails.Status, httpContext.Request.Method, httpContext.Request.Path,
                problemDetails.Title);
        }

        httpContext.Response.StatusCode =
            problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }

    private static ProblemDetails Map(Exception exception) => exception switch
    {
        ValidationException validation => ValidationProblem(validation),

        NotFoundException notFound => new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Not found",
            Detail = notFound.Message
        },

        ForbiddenAccessException forbidden => new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = forbidden.Message
        },

        UnauthorizedAccessException => new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = "This operation requires a signed-in user."
        },

        // A failed sign-in or refresh attempt, not a missing token - see the type's own
        // comment. Its message is specific to what was wrong, so it is kept as-is.
        InvalidCredentialsException invalidCredentials => new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = invalidCredentials.Message
        },

        ConflictException conflict => ConflictProblem(conflict),

        // Two writers raced and the database refused the loser. The handler that checked
        // first would have returned 409 already; this catches the case where the check
        // passed for both of them, so the answer stays 409 rather than becoming a 500.
        DbUpdateException { InnerException: PostgresException { SqlState: UniqueViolation } }
            => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "This record already exists."
            },

        DbUpdateException { InnerException: PostgresException { SqlState: CheckViolation } }
            => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid data",
                Detail = "The value breaks a rule enforced by the database."
            },

        // Someone else changed the row between our read and our write.
        DbUpdateConcurrencyException => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict",
            Detail = "This record was changed by someone else. Reload and try again."
        },

        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Unexpected error",
            Detail = "Something went wrong. The details were written to the server log."
        }
    };

    private static ProblemDetails ConflictProblem(ConflictException conflict)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict",
            Detail = conflict.Message
        };

        if (conflict.ErrorCode is { Length: > 0 } errorCode)
        {
            problem.Extensions["errorCode"] = errorCode;
        }

        // Whatever the feature attached, for a caller that needs to know which subject was
        // refused rather than only why - a checkout registering several events at once cannot
        // point at the failing line otherwise. This stays generic on purpose: the handler is
        // shared, so it copies the keys and never learns what any of them mean.
        //
        // errorCode is written first and deliberately not overwritable here, so a feature
        // cannot quietly redefine the one field every caller already branches on.
        foreach (var (key, value) in conflict.Extensions)
        {
            if (key != "errorCode")
            {
                problem.Extensions[key] = value;
            }
        }

        return problem;
    }

    private static ValidationProblemDetails ValidationProblem(ValidationException exception)
    {
        var failures = exception.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToList();

        var errors = failures.ToDictionary(
            group => group.Key,
            group => group.Select(failure => failure.ErrorMessage).ToArray());

        var problemDetails = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed"
        };

        // The messages above are English on every screen: FluentValidation is pinned to the
        // invariant culture (ADR-0012), deliberately, so a message is never a thing a client
        // can put in front of a user in one of the other five languages. The codes are, and
        // they ride alongside rather than replacing anything - a caller that does not know
        // this extension reads exactly what it read before (#158).
        //
        // A rule with no explicit WithErrorCode still reports FluentValidation's own default
        // ("NotNullValidator" and friends). That is left as it comes: a client maps the codes
        // it knows and falls back for the rest, so an unmapped code costs a generic message
        // rather than a wrong one.
        problemDetails.Extensions["errorCodes"] = failures.ToDictionary(
            group => group.Key,
            group => group.Select(failure => failure.ErrorCode).ToArray());

        return problemDetails;
    }
}
