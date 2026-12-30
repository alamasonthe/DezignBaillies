using System.Diagnostics;

namespace Unit;

/// <summary>Collects the errors of the bindings, for example a property that does not exist.</summary>
internal sealed class BindingErrorListener : TraceListener
{
    public IList<string> Messages { get; set; } = [];

    public BindingErrorListener()
    {
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
        PresentationTraceSources.DataBindingSource.Listeners.Add(this);
    }

    public override void Write(string? message)
    {
    }

    public override void WriteLine(string? message) => Messages.Add(message ?? "");

    protected override void Dispose(bool disposing)
    {
        PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
        base.Dispose(disposing);
    }
}
