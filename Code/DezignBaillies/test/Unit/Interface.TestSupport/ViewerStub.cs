namespace TestSupport;

public sealed class ViewerStub : IDisposable
{
    public int DisposeCount { get; set; }

    public void Dispose() => DisposeCount++;
}
