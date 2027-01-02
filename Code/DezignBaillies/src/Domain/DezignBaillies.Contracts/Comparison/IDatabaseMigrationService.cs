using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Comparison;

public interface IDatabaseMigrationService
{
    /// <summary>Writes the script that changes the compared database for the chosen differences. The script is never run.</summary>
    /// <returns>Only a comment when the SQL texts of a structure cannot be read, because the script would lose them. Null when the module of the database cannot write one.</returns>
    string? WriteScript(IDatabase reference, IDatabase compared, IDatabaseComparison comparison, IList<IDatabaseObjectDifference> differences);
}
