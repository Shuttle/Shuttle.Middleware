namespace Shuttle.Middleware.Tests;

public interface IDeployPayloadMiddleware : IMiddleware<IPayloadState>;

public class DeployPayloadMiddleware(ITrace trace) : IDeployPayloadMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IPayloadState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Entries.Add("deploy-payload");

        if (!context.State.Ignited)
        {
            throw new InvalidOperationException("Cannot deploy the payload of a vehicle that has not been ignited.");
        }

        context.State.PayloadDeployed = true;

        await next(cancellationToken);
    }
}
