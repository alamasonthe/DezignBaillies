using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;

public interface ISqlSyntaxService
{
    /// <summary>Gives the syntax for the dialect of a database, or null when no contribution provides it.</summary>
    ISqlSyntax? GetSyntax(IDatabase database);
}
