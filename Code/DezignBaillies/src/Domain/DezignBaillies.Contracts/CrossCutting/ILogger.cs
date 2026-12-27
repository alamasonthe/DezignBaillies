namespace DezignBaillies.Contracts.CrossCutting
{
    public interface ILogger
    {
        event Action<string>? LineLogged;

        void Log(LogLevelEnum logLevel, string message);
    }
}
