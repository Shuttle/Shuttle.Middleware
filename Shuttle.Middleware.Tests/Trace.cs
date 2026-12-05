namespace Shuttle.Middleware.Tests;

public interface ITrace
{
    List<string> Entries { get; }
    bool? HadTransaction { get; set; }
}

public class Trace : ITrace
{
    public List<string> Entries { get; } = [];
    public bool? HadTransaction { get; set; }
}
