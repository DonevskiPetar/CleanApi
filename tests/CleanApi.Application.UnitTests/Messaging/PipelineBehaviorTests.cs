using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Domain.Common;

namespace CleanApi.Application.UnitTests.Messaging;

/// <summary>Shows how to test the handler pipeline in isolation with your own request, handler and behaviors.</summary>
public sealed class PipelineBehaviorTests
{
    [Fact]
    public async Task Behaviors_RunInRegistrationOrder_AroundTheHandler()
    {
        var log = new List<string>();
        var handler = new QueryHandlerPipeline<PingQuery, string>(
            new PingQueryHandler(log),
            [new OuterBehavior(log), new InnerBehavior(log)]);

        var result = await handler.Handle(new PingQuery(), TestContext.Current.CancellationToken);

        Assert.Equal("pong", result.Value);
        Assert.Equal(["outer:before", "inner:before", "handler", "inner:after", "outer:after"], log);
    }

    public sealed record PingQuery : IQuery<string>;

    private sealed class PingQueryHandler(List<string> log) : IQueryHandler<PingQuery, string>
    {
        public Task<Result<string>> Handle(PingQuery request, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.FromResult<Result<string>>("pong");
        }
    }

    private sealed class OuterBehavior(List<string> log) : IPipelineBehavior<PingQuery, Result<string>>
    {
        public async Task<Result<string>> Handle(
            PingQuery request, RequestHandlerDelegate<Result<string>> next, CancellationToken cancellationToken)
        {
            log.Add("outer:before");
            var response = await next(cancellationToken);
            log.Add("outer:after");
            return response;
        }
    }

    private sealed class InnerBehavior(List<string> log) : IPipelineBehavior<PingQuery, Result<string>>
    {
        public async Task<Result<string>> Handle(
            PingQuery request, RequestHandlerDelegate<Result<string>> next, CancellationToken cancellationToken)
        {
            log.Add("inner:before");
            var response = await next(cancellationToken);
            log.Add("inner:after");
            return response;
        }
    }
}
