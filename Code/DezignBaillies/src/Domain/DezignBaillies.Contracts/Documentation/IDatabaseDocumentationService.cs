using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Documentation;

public interface IDatabaseDocumentationService
{
    /// <summary>Writes the documentation of a whole database from its last analysis, without any connection to it.</summary>
    /// <param name="databaseType">Name shown to the user, for example "SQL Server", or null.</param>
    IDatabaseDocumentation Create(IDatabase database, string? databaseType, IDatabaseStructure structure);
}
