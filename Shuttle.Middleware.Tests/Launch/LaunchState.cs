namespace Shuttle.Middleware.Tests;

public class LaunchState(bool cryogenic = false, bool weatherClear = true) : IVehicleState, IPayloadState
{
    public bool WeatherClear { get; } = weatherClear;
    public bool Cryogenic { get; } = cryogenic;
    public bool Fuelled { get; set; }
    public bool TanksPressurized { get; set; }
    public bool Ignited { get; set; }
    public bool PayloadDeployed { get; set; }
}
