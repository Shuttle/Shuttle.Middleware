using Microsoft.AspNetCore.Http.Features;
using Shuttle.Contract;

namespace Shuttle.Middleware;

public class MiddlewareContext<TState>(Type middlewareType, TState state, IServiceProvider serviceProvider) : IMiddlewareContext<TState> where TState : class
{
    public Type MiddlewareType { get; } = Guard.AgainstNull(middlewareType);
    public TState State { get; } = Guard.AgainstNull(state);
    object IMiddlewareContext.State => State;
    public IFeatureCollection Features { get; } = new FeatureCollection();
    public IServiceProvider ServiceProvider { get; } = Guard.AgainstNull(serviceProvider);
    public bool Aborted { get; private set; }

    public void Abort()
    {
        Aborted = true;
    }
}
