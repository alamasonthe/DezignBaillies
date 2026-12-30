using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class ScriptStorageStub : IScriptStorage
{
    public string? Saved { get; set; }
    public Exception? Error { get; set; }

    public Task SaveAsync(string path, string script)
    {
        Saved = script;
        return Error is null ? Task.CompletedTask : throw Error;
    }
}
