namespace DezignBaillies.Services;

/// <summary>Tells the user what the application is doing. The window shows the last text.</summary>
public class StatusService
{
    public event Action<string>? Changed;

    public void Show(string text) => Changed?.Invoke(text);
}
