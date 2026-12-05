namespace Shuttle.Middleware.Tests;

/// <summary>
///     A capability interface: middleware that only need the launch vehicle are written against this interface and may be
///     used in any composite middleware whose state implements it.
/// </summary>
public interface IVehicleState
{
    bool WeatherClear { get; }
    bool Cryogenic { get; }
    bool Fuelled { get; set; }
    bool TanksPressurized { get; set; }
    bool Ignited { get; set; }
}
