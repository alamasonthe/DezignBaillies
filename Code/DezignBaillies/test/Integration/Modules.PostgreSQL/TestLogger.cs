using DezignBaillies.Contracts.CrossCutting;

namespace Integration;

internal class TestLogger : ILogger
{
    public IList<string> Messages { get; set; } = [];

    public event Action<string>? LineLogged;

    public void Log(LogLevelEnum logLevel, string message)
    {
        Messages.Add(message);
        LineLogged?.Invoke(message);
    }
}
