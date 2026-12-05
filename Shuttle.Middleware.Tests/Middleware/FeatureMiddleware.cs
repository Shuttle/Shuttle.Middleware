using Microsoft.AspNetCore.Http.Features;

namespace Shuttle.Middleware.Tests;

public class InvocationMarker;

public interface IFeatureMiddleware : IMiddleware<object>;

/// <summary>
///     Records whether a feature from a previous invocation leaked into this one and then sets a new one.
/// </summary>
public class FeatureMiddleware(ITrace trace) : IFeatureMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add(context.Features.Get<InvocationMarker>() != null ? "feature-leaked" : "feature-clean");

        context.Features.Set(new InvocationMarker());

        await next(cancellationToken);
    }
}
