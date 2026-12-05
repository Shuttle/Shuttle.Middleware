namespace Shuttle.Middleware.Tests;

public interface IPayloadState
{
    bool Ignited { get; }
    bool PayloadDeployed { get; set; }
}
