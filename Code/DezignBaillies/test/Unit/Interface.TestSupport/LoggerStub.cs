using DezignBaillies.Contracts.CrossCutting;

namespace TestSupport;

public class LoggerStub : ILogger
{
    public IList<string> Lines { get; set; } = [];

    public event Action<string>? LineLogged;

    public void Log(LogLevelEnum logLevel, string message)
    {
        Lines.Add(message);
        LineLogged?.Invoke(message);
    }
}
