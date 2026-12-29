using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Comparison;

public class DatabaseComparisonService(IDatabaseRepository repository, ISqlSyntaxService syntaxes) : IDatabaseComparisonService
{
    // Two types of databases do not describe their columns with the same words.
    public bool CanCompare(IDatabase reference, IDatabase compared) => reference.Id != compared.Id
        && reference.ConnectionSettings?.ContributionId is { } type && type == compared.ConnectionSettings?.ContributionId;

    public async Task<IDatabaseComparison?> CompareAsync(IDatabase reference, IDatabase compared)
    {
        if (reference.Id is not { } referenceId || compared.Id is not { } comparedId
            || await repository.GetStructureAsync(referenceId) is not { } first
            || await repository.GetStructureAsync(comparedId) is not { } second)
            return null;

        return new StructureComparer(first, second, new SqlTextNormalizer(syntaxes.GetSyntax(reference))).Compare();
    }

    public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)> CompareLines(IPropertyDifference property)
    {
        var (first, second) = (GetLines(property.ReferenceValue), GetLines(property.ComparedValue));
        var lines = LineComparer.Compare(first, second, line => string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

        // The same text cut into other lines is not a difference.
        if (property.State == PropertyStateEnum.Same)
            return lines.Select(line => (line.Reference, line.Compared, false)).ToList();

        // The spacing inside a string is one, and it must be visible.
        return property.State == PropertyStateEnum.Different && lines.All(line => !line.IsDifferent) ? LineComparer.Compare(first, second, line => line) : lines;
    }

    private static string[] GetLines(string? text) => text?.ReplaceLineEndings("\n").Split('\n') ?? [];
}
