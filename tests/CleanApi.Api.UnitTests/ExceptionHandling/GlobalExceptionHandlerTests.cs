using System.Text.Json;
using CleanApi.Api.ExceptionHandling;
using CleanApi.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CleanApi.Api.UnitTests.ExceptionHandling;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task UnhandledPersistenceConflict_Returns409()
    {
        var (statusCode, body) = await HandleAsync(new ConcurrencyConflictException());

        Assert.Equal(StatusCodes.Status409Conflict, statusCode);
        Assert.Equal(StatusCodes.Status409Conflict, body.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutLeakingDetails()
    {
        var (statusCode, body) = await HandleAsync(new InvalidOperationException("secret connection string"));

        Assert.Equal(StatusCodes.Status500InternalServerError, statusCode);
        Assert.Equal("An unexpected error occurred.", body.GetProperty("title").GetString());
        Assert.DoesNotContain("secret", body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancellationAfterTheClientLeft_Returns499WithoutABody()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var httpContext = CreateHttpContext(out var provider);
        await using var _ = provider;
        httpContext.RequestAborted = aborted.Token;

        var handled = await CreateHandler(provider).TryHandleAsync(
            httpContext, new OperationCanceledException(aborted.Token), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(499, httpContext.Response.StatusCode);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }

    private static async Task<(int StatusCode, JsonElement Body)> HandleAsync(Exception exception)
    {
        var httpContext = CreateHttpContext(out var provider);
        await using var _ = provider;

        var handled = await CreateHandler(provider).TryHandleAsync(
            httpContext, exception, TestContext.Current.CancellationToken);
        Assert.True(handled);

        httpContext.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(
            httpContext.Response.Body, cancellationToken: TestContext.Current.CancellationToken);

        return (httpContext.Response.StatusCode, document.RootElement.Clone());
    }

    private static DefaultHttpContext CreateHttpContext(out ServiceProvider provider)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        httpContext.Response.Body = new MemoryStream();
        return httpContext;
    }

    private static GlobalExceptionHandler CreateHandler(IServiceProvider provider) => new(
        provider.GetRequiredService<IProblemDetailsService>(),
        NullLogger<GlobalExceptionHandler>.Instance);
}
