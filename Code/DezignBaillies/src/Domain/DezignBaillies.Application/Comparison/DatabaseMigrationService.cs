using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.Comparison;

public class DatabaseMigrationService(ISqlSyntaxService syntaxes) : IDatabaseMigrationService
{
    public string? WriteScript(IDatabase reference, IDatabase compared, IDatabaseComparison comparison, IList<IDatabaseObjectDifference> differences)
    {
        if (syntaxes.GetSyntax(compared) is not { } syntax)
            return null;

        var errors = new[] { (reference.Name, comparison.Reference.TextsError), (compared.Name, comparison.Compared.TextsError) }
            .Where(item => item.TextsError is not null)
            .Select(item => $"-- {item.Name.ReplaceLineEndings(" ")}: {item.TextsError}\n")
            .ToList();
        if (errors.Count > 0)
            return $"-- No script was written.\n{string.Concat(errors)}";

        return syntax.WriteMigration(new DatabaseMigration
        {
            ReferenceName = reference.Name,
            ComparedName = compared.Name,
            ReferenceAnalyzedAt = reference.LastAnalyzedAt,
            ComparedAnalyzedAt = compared.LastAnalyzedAt,
            Comparison = comparison,
            Differences = differences
        });
    }
}
