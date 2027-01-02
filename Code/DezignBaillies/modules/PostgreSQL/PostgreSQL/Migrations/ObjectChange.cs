using DezignBaillies.Contracts.Comparison;

namespace PostgreSQL.Migrations;

/// <summary>A chosen difference that the script handles.</summary>
internal class ObjectChange(IDatabaseObjectDifference difference)
{
    internal IDatabaseObjectDifference Difference { get; set; } = difference;

    /// <summary>The object as it must become. Null when the model does not have it.</summary>
    internal object? Reference { get; set; } = difference.ReferenceObject;

    /// <summary>The present object. Null when it must be created.</summary>
    internal object? Compared { get; set; } = difference.ComparedObject;

    internal string Name => Difference.OwnerName is null
        ? $"{DifferenceText.GetDatabaseObjectType(Difference)} {SqlText.GetName(Difference.SchemaName, Difference.Name)}"
        : $"{DifferenceText.GetDatabaseObjectType(Difference)} {SqlText.Quote(Difference.Name)} of {SqlText.GetName(Difference.SchemaName, Difference.OwnerName)}";
}
