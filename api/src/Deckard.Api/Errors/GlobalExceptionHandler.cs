using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Polly.Timeout;

namespace Deckard.Api.Errors;

/// <summary>
/// Maps unhandled exceptions to ProblemDetails (research R9). Business-rule violations never get here:
/// endpoints return typed Conflict results for those.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public const string DatabaseUnavailable =
        "O banco de dados está indisponível no momento. Se o limite gratuito deste mês tiver sido atingido, ele volta no dia 1º.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var sqlNumber = (exception as SqlException ?? exception.InnerException as SqlException)?.Number;
        logger.LogError(exception, "Unhandled exception (SQL error {SqlErrorNumber})", sqlNumber);

        var (status, title, detail) = exception switch
        {
            SqlException { Number: SqlErrors.UniqueIndex or SqlErrors.UniqueConstraint } e =>
                (StatusCodes.Status409Conflict, "Conflito", ConstraintMessages.For(e.Message)),
            SqlException { Number: SqlErrors.ConstraintConflict } e =>
                (StatusCodes.Status400BadRequest, "Dados inválidos", ConstraintMessages.For(e.Message)),
            DatabaseUnavailableException or TimeoutRejectedException =>
                (StatusCodes.Status503ServiceUnavailable, "Banco de dados indisponível", DatabaseUnavailable),
            SqlException e when SqlErrors.IsTransient(e) =>
                (StatusCodes.Status503ServiceUnavailable, "Banco de dados indisponível", DatabaseUnavailable),
            _ => (StatusCodes.Status500InternalServerError, "Erro inesperado", "Ocorreu um erro inesperado. Tente novamente."),
        };

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail },
        });
    }
}
