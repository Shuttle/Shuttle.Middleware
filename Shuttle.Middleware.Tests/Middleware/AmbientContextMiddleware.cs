namespace Shuttle.Middleware.Tests;

public static class AmbientContext
{
    private static readonly AsyncLocal<string?> Value = new();

    public static string? Current
    {
        get => Value.Value;
        set => Value.Value = value;
    }
}

public interface IAmbientContextMiddleware : IMiddleware<object>;

/// <summary>
///     Establishes an `AsyncLocal` value before calling `next` and records the value it sees once `next` returns.
/// </summary>
public class AmbientContextMiddleware(ITrace trace) : IAmbientContextMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var previous = AmbientContext.Current;

        AmbientContext.Current = "outer";

        try
        {
            await next(cancellationToken);

            trace.Entries.Add($"ambient-after-next:{AmbientContext.Current ?? "(null)"}");
        }
        finally
        {
            AmbientContext.Current = previous;
        }
    }
}

public interface IAmbientProbeMiddleware : IMiddleware<object>;

/// <summary>
///     Records the `AsyncLocal` value after an async continuation and then changes it, which must not flow back upstream.
/// </summary>
public class AmbientProbeMiddleware(ITrace trace) : IAmbientProbeMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        await Task.Yield();

        trace.Entries.Add($"ambient-seen:{AmbientContext.Current ?? "(null)"}");

        AmbientContext.Current = "inner";

        await next(cancellationToken);
    }
}
