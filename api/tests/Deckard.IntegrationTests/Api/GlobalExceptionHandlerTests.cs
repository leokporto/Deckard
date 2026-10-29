using Deckard.Api.Errors;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.Timeout;
using Shouldly;

namespace Deckard.IntegrationTests.Api;

/// <summary>The 503 body is the contract in specs/002-sqlserver-vm/contracts/http-errors.md (FR-003).</summary>
public sealed class GlobalExceptionHandlerTests
{
    public static TheoryData<Exception> UnavailableExceptions() =>
    [
        new DatabaseUnavailableException(new InvalidOperationException("connection refused")),
        new TimeoutRejectedException(),
    ];

    [Theory]
    [MemberData(nameof(UnavailableExceptions))]
    public async Task Database_unavailable_returns_503_with_the_pt_BR_message(Exception exception)
    {
        var problemDetails = new CapturingProblemDetailsService();
        var handler = new GlobalExceptionHandler(problemDetails, NullLogger<GlobalExceptionHandler>.Instance);
        var httpContext = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        var written = problemDetails.Written.ShouldNotBeNull().ProblemDetails;
        written.Status.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        written.Title.ShouldBe("Banco de dados indisponível");
        written.Detail.ShouldBe("O banco de dados está indisponível no momento. Tente novamente.");
    }

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetailsContext? Written { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            Written = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Written = context;
            return ValueTask.FromResult(true);
        }
    }
}
