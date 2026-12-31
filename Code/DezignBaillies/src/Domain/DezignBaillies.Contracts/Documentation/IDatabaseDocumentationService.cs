using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Documentation;

public interface IDatabaseDocumentationService
{
    /// <summary>Gathers what is known about a whole database from its last analysis, without any connection to it.</summary>
    /// <param name="databaseType">For example "SQL Server", or null when it is not known.</param>
    IDatabaseDocumentation Create(IDatabase database, string? databaseType, IDatabaseStructure structure);
}
