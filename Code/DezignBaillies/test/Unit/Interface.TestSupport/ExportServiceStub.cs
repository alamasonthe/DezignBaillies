using DezignBaillies.Contracts.Export;

namespace TestSupport;

public class ExportServiceStub : IExportService
{
    public bool IsAvailable { get; set; } = true;
    public Exception? Error { get; set; }
    public IList<(object? Source, ExportFormatEnum Format, string Path)> Exported { get; set; } = [];

    public Task<bool> ExportAsync<T>(T source, ExportFormatEnum format, string path)
    {
        if (Error is not null)
            return Task.FromException<bool>(Error);

        if (IsAvailable)
            Exported.Add((source, format, path));
        return Task.FromResult(IsAvailable);
    }
}
