using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;

namespace DezignBaillies.Application.Comparison;

public class MigrationService(ISqlSyntaxService syntaxes) : IMigrationService
{
    public string? WriteScript(IDatabase reference, IDatabase compared, IDatabaseComparison comparison, IList<IDifference> differences) =>
        syntaxes.GetSyntax(compared)?.WriteMigration(new Migration
        {
            ReferenceName = reference.Name,
            ComparedName = compared.Name,
            ReferenceAnalyzedAt = reference.LastAnalyzedAt,
            ComparedAnalyzedAt = compared.LastAnalyzedAt,
            Comparison = comparison,
            Differences = differences
        });
}
