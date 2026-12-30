using System.Text;
using DezignBaillies.Contracts.Persistence;

namespace DiagramFiles;

public class ScriptStorage : IScriptStorage
{
    // Without the mark at the start of the file, the tools of SQL Server read the accents wrongly.
    public Task SaveAsync(string path, string script) => FileWriter.WriteAsync(path, script, new UTF8Encoding(true));
}
