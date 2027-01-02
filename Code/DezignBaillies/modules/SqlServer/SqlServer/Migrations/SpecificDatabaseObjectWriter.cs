using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SqlServer.Migrations;

/// <summary>Writes the sequences, the synonyms and the types.</summary>
internal class SpecificDatabaseObjectWriter(MigrationPlan plan, MigrationScript script)
{
    private static IList<string> WrittenTypes { get; set; } = [SpecificDatabaseObjectTypeNames.Synonym, SpecificDatabaseObjectTypeNames.Type, SpecificDatabaseObjectTypeNames.Sequence];

    internal void Write()
    {
        foreach (var kind in WrittenTypes)
        {
            foreach (var difference in GetDifferences().Where(difference => difference.SpecificDatabaseObjectType == kind && difference.ReferenceObject is not null))
                Write(difference, (ISpecificDatabaseObject)difference.ReferenceObject!, difference.ComparedObject as ISpecificDatabaseObject);
        }

        // The triggers of the database are written with the other ones.
        foreach (var difference in GetDifferences().Where(difference => !WrittenTypes.Contains(difference.SpecificDatabaseObjectType!) && difference.SpecificDatabaseObjectType != SpecificDatabaseObjectTypeNames.DatabaseTrigger))
            script.AddOmission($"{DifferenceText.GetDatabaseObjectType(difference)} {GetName(difference)} is {(difference.State == DifferenceEnum.Different ? "different"
                : difference.State == DifferenceEnum.OnlyInReference ? "missing" : "only in this database")}. The script does not handle this kind of object.");
    }

    private IEnumerable<IDatabaseObjectDifference> GetDifferences() =>
        plan.Differences.Where(difference => (difference.ReferenceObject ?? difference.ComparedObject) is ISpecificDatabaseObject);

    private static string GetName(IDatabaseObjectDifference difference) => SqlText.GetName(difference.SchemaName, difference.Name);

    private void Write(IDatabaseObjectDifference difference, ISpecificDatabaseObject reference, ISpecificDatabaseObject? compared)
    {
        var name = GetName(difference);
        if (difference.SpecificDatabaseObjectType == SpecificDatabaseObjectTypeNames.Synonym)
            script.Add($"Synonym {name}", $"{(compared is null ? "" : $"DROP SYNONYM {name};{Environment.NewLine}")}CREATE SYNONYM {name} FOR {SqlText.GetProperty(reference, PropertyNames.Target)};");
        else if (difference.SpecificDatabaseObjectType == SpecificDatabaseObjectTypeNames.Sequence)
            WriteSequence(name, reference, compared);
        else if (SqlText.GetProperty(reference, PropertyNames.Kind) != PropertyNames.AliasType)
            script.AddOmission($"Type {name} is a table type. The script does not handle this kind of type.");
        else if (compared is not null)
            script.AddOmission($"Type {name} is different. SQL Server cannot change a type: another one must replace it in all the columns and parameters that use it.");
        else
            script.Add($"Type {name}", $"CREATE TYPE {name} FROM {SqlText.GetProperty(reference, PropertyNames.BaseType)} {(SqlText.GetProperty(reference, PropertyNames.AcceptsNull) == "No" ? "NOT NULL" : "NULL")};");
    }

    private void WriteSequence(string name, ISpecificDatabaseObject reference, ISpecificDatabaseObject? compared)
    {
        var cache = SqlText.GetProperty(reference, PropertyNames.Cache);
        var rules = $"INCREMENT BY {SqlText.GetProperty(reference, PropertyNames.Increment)} MINVALUE {SqlText.GetProperty(reference, PropertyNames.Minimum)} "
            + $"MAXVALUE {SqlText.GetProperty(reference, PropertyNames.Maximum)} {(SqlText.GetProperty(reference, PropertyNames.StartsAgain) == "Yes" ? "CYCLE" : "NO CYCLE")} "
            + (cache == "No" ? "NO CACHE" : cache == PropertyNames.DefaultSize ? "CACHE" : $"CACHE {cache}");
        var type = SqlText.GetProperty(reference, PropertyNames.DataType);
        if (compared is null)
            script.Add($"Sequence {name}", $"CREATE SEQUENCE {name} AS {type} START WITH {SqlText.GetProperty(reference, PropertyNames.Start)} {rules};");
        else if (type != SqlText.GetProperty(compared, PropertyNames.DataType))
            script.AddOmission($"Sequence {name} has another data type ({type}). SQL Server cannot change it: the sequence must be created again.");
        else if (reference.Properties.Any(property => property.Name != PropertyNames.Start && property.Value != SqlText.GetProperty(compared, property.Name)))
            script.Add($"Sequence {name}. Its next number stays the same.", $"ALTER SEQUENCE {name} {rules};");
        else
            script.AddOmission($"Sequence {name} has another start. Only its next number matters now, and the structure does not contain it.");
    }

    internal void WriteDeletions()
    {
        foreach (var difference in GetDifferences().Where(difference => difference.State == DifferenceEnum.OnlyInCompared && WrittenTypes.Contains(difference.SpecificDatabaseObjectType!)))
        {
            script.AddInactive($"Delete the {DifferenceText.GetDatabaseObjectType(difference).ToLowerInvariant()} {GetName(difference)}", $"DROP {DifferenceText.GetDatabaseObjectType(difference).ToUpperInvariant()} {GetName(difference)};",
                difference.SpecificDatabaseObjectType == SpecificDatabaseObjectTypeNames.Sequence ? new MigrationWarning("The number that the sequence reached is lost.", true) : null);
        }
    }
}
