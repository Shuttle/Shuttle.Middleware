using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Extensions.Options;

namespace Shuttle.Middleware;

/// <summary>
///     A composite middleware: invokes the middleware defined for the concrete type (see
///     `MiddlewareBuilder.AddMiddleware{TMiddleware}(Action{MiddlewareDefinition})`), resolved from the service provider or
///     defined in-line as delegates (`MiddlewareDefinition.Add`), as a chain in which every middleware
///     wraps the middleware that follow it.  It holds no per-invocation data: every invocation receives its own state and
///     context, so an instance may be reused freely.
/// </summary>
/// <remarks>
///     <para>
///         As a middleware, it may be nested in the definition of another composite middleware (the equivalent of a
///         stage).  A nested composite middleware:
///     </para>
///     <list type="bullet">
///         <item>shares the outer context (state, features and abort status);</item>
///         <item>
///             invokes its own middleware as a self-contained chain and only then continues the outer chain, so ambient
///             context established by one of its middleware is scoped to it; to wrap it and everything that follows it,
///             insert a middleware before it in the outer definition;
///         </item>
///         <item>stops the outer chain when one of its middleware aborts.</item>
///     </list>
///     <para>
///         There is no protection against a composite middleware that contains itself, directly or indirectly: as with
///         any middleware that invokes other middleware, that recursion is the responsibility of the definition.
///     </para>
///     <para>
///         The state type of a nested composite middleware only needs to be compatible with the outer state, so one over
///         a capability interface (e.g. `Middleware{ITransportMessageState}`) may be nested in any composite middleware
///         whose state implements that interface.
///     </para>
/// </remarks>
public class Middleware<TState>(IServiceProvider serviceProvider) : IMiddleware<TState> where TState : class
{
    public IServiceProvider ServiceProvider { get; } = Guard.AgainstNull(serviceProvider);

    /// <summary>
    ///     Invokes the middleware as the outermost middleware against the given state, which should be a new instance for
    ///     every invocation.
    /// </summary>
    /// <returns>`true` when all middleware has been invoked; `false` when the invocation was aborted.</returns>
    public virtual async Task<bool> InvokeAsync(TState state, CancellationToken cancellationToken = default)
    {
        var middlewareType = GetType();
        var options = GetOptions();
        var context = new MiddlewareContext<TState>(middlewareType, Guard.AgainstNull(state), ServiceProvider);
        var eventArgs = new MiddlewareEventArgs(context, middlewareType);

        await RaiseAsync(options.MiddlewareStarting, eventArgs, cancellationToken).ConfigureAwait(false);

        try
        {
            await InvokeDefinitionAsync(context, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
        {
            await RaiseAsync(options.MiddlewareFailed, new(context, middlewareType, ex), cancellationToken).ConfigureAwait(false);

            throw;
        }

        if (context.Aborted)
        {
            await RaiseAsync(options.MiddlewareAborted, eventArgs, cancellationToken).ConfigureAwait(false);

            return false;
        }

        await RaiseAsync(options.MiddlewareCompleted, eventArgs, cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    ///     Invokes this middleware nested in an outer composite middleware.
    /// </summary>
    async Task IMiddleware<TState>.InvokeAsync(IMiddlewareContext<TState> context, MiddlewareDelegate next, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(context);
        Guard.AgainstNull(next);

        await InvokeDefinitionAsync(context, GetOptions(), cancellationToken).ConfigureAwait(false);

        if (!context.Aborted)
        {
            await next(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task InvokeDefinitionAsync(IMiddlewareContext<TState> context, MiddlewareOptions options, CancellationToken cancellationToken)
    {
        var compositeType = GetType();
        var middleware = ServiceProvider.GetRequiredService<IMiddlewareDefinitionProvider>().GetMiddleware(compositeType);

        await new Invocation(compositeType, middleware, context, options).InvokeAsync(0, cancellationToken).ConfigureAwait(false);
    }

    private MiddlewareOptions GetOptions()
    {
        return ServiceProvider.GetRequiredService<IOptions<MiddlewareOptions>>().Value;
    }

    /// <summary>
    ///     An `OperationCanceledException` raised while no cancellation has been requested (such as an `HttpClient`
    ///     timeout) is an ordinary failure.
    /// </summary>
    private static bool IsCancellation(Exception exception, CancellationToken cancellationToken)
    {
        return exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
    }

    private static Task RaiseAsync<T>(AsyncEvent<T> asyncEvent, T eventArgs, CancellationToken cancellationToken)
    {
        return asyncEvent.Count == 0 ? Task.CompletedTask : asyncEvent.InvokeAsync(eventArgs, cancellationToken);
    }

    private sealed class Invocation(Type compositeType, IReadOnlyList<MiddlewareDescriptor> descriptors, IMiddlewareContext<TState> context, MiddlewareOptions options)
    {
        public Task InvokeAsync(int index, CancellationToken cancellationToken)
        {
            return context.Aborted || index >= descriptors.Count
                ? Task.CompletedTask
                : InvokeMiddlewareAsync(index, cancellationToken);
        }

        private async Task InvokeMiddlewareAsync(int index, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var descriptor = descriptors[index];
            var middlewareType = descriptor.MiddlewareType;
            var middleware = (IMiddleware<TState>)(descriptor.Instance ?? context.ServiceProvider.GetService(middlewareType) ?? throw new InvalidOperationException(string.Format(Resources.MiddlewareNotResolvedException, middlewareType.FullName, compositeType.FullName)));
            var eventArgs = new MiddlewareEventArgs(context, middlewareType);
            var nextInvoked = false;

            await RaiseAsync(options.MiddlewareStarting, eventArgs, cancellationToken).ConfigureAwait(false);

            try
            {
                await middleware.InvokeAsync(context, nextCancellationToken =>
                {
                    nextInvoked = true;

                    return InvokeAsync(index + 1, nextCancellationToken);
                }, cancellationToken).ConfigureAwait(false);

                if (!nextInvoked && !context.Aborted && !descriptor.IsTerminal)
                {
                    throw new InvalidOperationException(string.Format(Resources.MiddlewareNextNotInvokedException, middlewareType.FullName, compositeType.FullName));
                }
            }
            catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
            {
                await RaiseAsync(options.MiddlewareFailed, new(context, middlewareType, ex), cancellationToken).ConfigureAwait(false);

                throw;
            }

            await RaiseAsync(options.MiddlewareCompleted, eventArgs, cancellationToken).ConfigureAwait(false);
        }
    }
}
