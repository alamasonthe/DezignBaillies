using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the sequences, the types, the extensions and the event triggers.</summary>
internal class SpecificDatabaseObjectWriter(MigrationPlan plan)
{
    private static string? Get(ISpecificDatabaseObject source, string property) => SqlText.GetProperty(source, property);

    private static string GetName(ISpecificDatabaseObject source) => SqlText.GetName(source.SchemaName, source.Name);

    /// <summary>The chosen objects of one kind, with the present ones. The removed ones are not there.</summary>
    private IEnumerable<(ISpecificDatabaseObject Reference, ISpecificDatabaseObject? Compared)> GetChanges(string kind) => plan.Changes
        .Where(change => change.Difference.SpecificDatabaseObjectType == kind && change.Reference is ISpecificDatabaseObject).Select(change => ((ISpecificDatabaseObject)change.Reference!, change.Compared as ISpecificDatabaseObject));

    internal IEnumerable<MigrationStep> GetSteps() => GetChanges(SpecificDatabaseObjectTypeNames.Type).Select(change => CreateStep(change.Reference, change.Compared is { } compared ? ChangeType(change.Reference, compared) : [CreateType(change.Reference)]))
        .Concat(GetChanges(SpecificDatabaseObjectTypeNames.Sequence).Select(change => CreateStep(change.Reference, [WriteSequence(change.Reference, change.Compared)])));

    private MigrationStep CreateStep(ISpecificDatabaseObject source, IEnumerable<MigrationCommand> commands) =>
        new() { SchemaName = source.SchemaName, Name = source.Name, References = plan.GetReferences(source), Commands = commands.ToList() };

    private static MigrationCommand WriteSequence(ISpecificDatabaseObject reference, ISpecificDatabaseObject? compared) => MigrationCommand.Create(
        $"Sequence {GetName(reference)}{(compared is null ? "" : ". Its next number still follows the last one.")}",
        $"{(compared is null ? "CREATE" : "ALTER")} SEQUENCE {GetName(reference)} AS {Get(reference, PropertyNames.DataType)} INCREMENT BY {Get(reference, PropertyNames.Increment)} "
        + $"MINVALUE {Get(reference, PropertyNames.Minimum)} MAXVALUE {Get(reference, PropertyNames.Maximum)} START WITH {Get(reference, PropertyNames.Start)} "
        + $"CACHE {Get(reference, PropertyNames.Cache)} {(Get(reference, PropertyNames.StartsAgain) == "Yes" ? "CYCLE" : "NO CYCLE")};",
        compared is null || (Get(reference, PropertyNames.Minimum) == Get(compared, PropertyNames.Minimum) && Get(reference, PropertyNames.Maximum) == Get(compared, PropertyNames.Maximum)) ? null
            : new MigrationWarning("If the last number is outside of the new limits, PostgreSQL refuses them and nothing is changed."));

    #region Types

    private static MigrationCommand CreateType(ISpecificDatabaseObject type)
    {
        var (name, kind) = (GetName(type), Get(type, PropertyNames.Kind));
        if (kind == PropertyNames.Domain)
        {
            var checks = SqlText.Split(Get(type, PropertyNames.CheckConstraint), "; ");
            return MigrationCommand.Create($"Domain {name}", $"CREATE DOMAIN {name} AS {Get(type, PropertyNames.BaseType)}"
                + (Get(type, PropertyNames.DefaultValue) is { } value ? $" DEFAULT {value}" : "") + (Get(type, PropertyNames.AcceptsNull) == "No" ? " NOT NULL" : "")
                + string.Concat(checks.Select(check => $" {check}")) + ";");
        }

        return MigrationCommand.Create($"Type {name}", kind == PropertyNames.Enumeration ? $"CREATE TYPE {name} AS ENUM ({Get(type, PropertyNames.Values)});"
            : kind == PropertyNames.Range ? $"CREATE TYPE {name} AS RANGE (SUBTYPE = {Get(type, PropertyNames.LimitType)});"
            : $"CREATE TYPE {name} AS ({Get(type, PropertyNames.Attributes)});",
            kind == PropertyNames.Range ? new MigrationWarning("The structure only contains the type of the limits. Check the other options of this range.") : null);
    }

    private static IEnumerable<MigrationCommand> ChangeType(ISpecificDatabaseObject reference, ISpecificDatabaseObject compared)
    {
        var (name, kind) = (GetName(compared), Get(reference, PropertyNames.Kind));
        if (kind != Get(compared, PropertyNames.Kind) || kind == PropertyNames.Range)
            return [MigrationCommand.CreateOmission($"Type {name}: PostgreSQL cannot change it. All that uses it would need another type.")];
        return kind == PropertyNames.Enumeration ? ChangeEnumeration(name, reference, compared)
            : kind == PropertyNames.CompositeType ? ChangeComposite(name, reference, compared) : ChangeDomain(name, reference, compared);
    }

    private static IEnumerable<MigrationCommand> ChangeEnumeration(string name, ISpecificDatabaseObject reference, ISpecificDatabaseObject compared)
    {
        var (wanted, present) = (SqlText.Split(Get(reference, PropertyNames.Values)), SqlText.Split(Get(compared, PropertyNames.Values)));
        foreach (var (value, index) in wanted.Select((value, index) => (value, index)).Where(item => !present.Contains(item.value)))
        {
            // The previous values are already there, thanks to the order of these commands.
            var next = wanted.Skip(index + 1).FirstOrDefault(present.Contains);
            var place = index > 0 ? $" AFTER {wanted[index - 1]}" : next is null ? "" : $" BEFORE {next}";
            yield return MigrationCommand.Create($"New value {value} of the type {name}", $"ALTER TYPE {name} ADD VALUE {value}{place};");
        }

        var removed = present.Except(wanted).ToList();
        if (removed.Count > 0)
            yield return MigrationCommand.CreateOmission($"Type {name}: PostgreSQL cannot delete a value of an enumeration. The model does not have {string.Join(", ", removed)}.");
        if (!wanted.Where(present.Contains).SequenceEqual(present.Where(wanted.Contains)))
            yield return MigrationCommand.CreateOmission($"Type {name}: the order of the values is not the same, and PostgreSQL cannot change it.");
    }

    private static IEnumerable<MigrationCommand> ChangeComposite(string name, ISpecificDatabaseObject reference, ISpecificDatabaseObject compared)
    {
        var (wanted, present) = (SqlText.Split(Get(reference, PropertyNames.Attributes)), SqlText.Split(Get(compared, PropertyNames.Attributes)));
        var presentNames = present.Select(GetAttributeName).ToList();
        foreach (var attribute in wanted.Where(attribute => !presentNames.Contains(GetAttributeName(attribute))))
            yield return MigrationCommand.Create($"New attribute of the type {name}: {attribute}", $"ALTER TYPE {name} ADD ATTRIBUTE {attribute};");

        var others = present.Except(wanted).ToList();
        if (others.Count > 0)
            yield return MigrationCommand.CreateOmission($"Type {name}: {string.Join(", ", others)} is not the same in the model ({Get(reference, PropertyNames.Attributes)}). "
                + "PostgreSQL refuses this change when a table uses the type, and the values would be lost or converted.");
        else if (!wanted.Where(present.Contains).Concat(wanted.Except(present)).SequenceEqual(wanted))
            yield return MigrationCommand.CreateOmission($"Type {name}: PostgreSQL cannot change the order of the attributes.");
    }

    private static string GetAttributeName(string attribute) => attribute[..SqlText.FindOutside(attribute, " ")];

    private static IEnumerable<MigrationCommand> ChangeDomain(string name, ISpecificDatabaseObject reference, ISpecificDatabaseObject compared)
    {
        if (Get(reference, PropertyNames.BaseType) != Get(compared, PropertyNames.BaseType))
            yield return MigrationCommand.CreateOmission($"Domain {name}: PostgreSQL cannot change its base type from {Get(compared, PropertyNames.BaseType)} to {Get(reference, PropertyNames.BaseType)}.");

        var refusal = "If a value that uses this domain does not meet it, PostgreSQL refuses it and nothing is changed.";
        if (Get(reference, PropertyNames.AcceptsNull) != Get(compared, PropertyNames.AcceptsNull))
            yield return Get(reference, PropertyNames.AcceptsNull) == "Yes" ? MigrationCommand.Create($"Domain {name} accepts NULL", $"ALTER DOMAIN {name} DROP NOT NULL;")
                : MigrationCommand.Create($"Domain {name} no longer accepts NULL", $"ALTER DOMAIN {name} SET NOT NULL;", new MigrationWarning(refusal));
        if (Get(reference, PropertyNames.DefaultValue) != Get(compared, PropertyNames.DefaultValue))
            yield return MigrationCommand.Create($"Default value of the domain {name}. It was: {Get(compared, PropertyNames.DefaultValue) ?? "none"}",
                $"ALTER DOMAIN {name} {(Get(reference, PropertyNames.DefaultValue) is { } value ? $"SET DEFAULT {value}" : "DROP DEFAULT")};");

        var (wanted, present) = (SqlText.Split(Get(reference, PropertyNames.CheckConstraint), "; "), SqlText.Split(Get(compared, PropertyNames.CheckConstraint), "; "));
        foreach (var check in present.Except(wanted))
            yield return MigrationCommand.Create($"The domain {name} loses this condition: {check}", GetCheckDeletion(name, check));
        foreach (var check in wanted.Except(present))
            yield return MigrationCommand.Create($"New condition of the domain {name}", $"ALTER DOMAIN {name} ADD {check};", new MigrationWarning(refusal));
    }

    // The analysis does not read the name of these constraints, so the script finds it.
    private static string GetCheckDeletion(string name, string check) => SqlText.GetBlock($"""
        DECLARE
            found name;
        BEGIN
            SELECT conname INTO STRICT found FROM pg_constraint WHERE contypid = {SqlText.GetText(name)}::regtype AND pg_get_constraintdef(oid) = {SqlText.GetText(check)} LIMIT 1;
            EXECUTE format({SqlText.GetText($"ALTER DOMAIN {name.Replace("%", "%%")} DROP CONSTRAINT %I")}, found);
        END
        """);

    #endregion

    #region Extensions and event triggers

    internal IEnumerable<MigrationCommand> GetExtensions()
    {
        foreach (var (reference, compared) in GetChanges(SpecificDatabaseObjectTypeNames.Extension))
        {
            var (name, version, schema) = (SqlText.Quote(reference.Name), Get(reference, PropertyNames.Version) ?? "", Get(reference, PropertyNames.Schema) ?? "public");
            var warning = new MigrationWarning("Its files must be on the server in this version. Otherwise, PostgreSQL refuses it and nothing is changed.");
            if (compared is null)
            {
                yield return MigrationCommand.Create($"Extension {name}", $"CREATE EXTENSION {name} WITH SCHEMA {SqlText.Quote(schema)} VERSION {SqlText.GetText(version)};", warning);
                continue;
            }

            if (Get(compared, PropertyNames.Schema) != schema)
                yield return MigrationCommand.CreateOmission($"Extension {name}: it is in the schema {Get(compared, PropertyNames.Schema)} here and {schema} in the model. Only some extensions can move, and their users would have to follow them.");
            var present = Get(compared, PropertyNames.Version) ?? "";
            if (Version.TryParse(version, out var wanted) && Version.TryParse(present, out var old) && wanted > old)
                yield return MigrationCommand.Create($"Extension {name}: version {present} becomes {version}", $"ALTER EXTENSION {name} UPDATE TO {SqlText.GetText(version)};", warning);
            else if (version != present)
                yield return MigrationCommand.CreateOmission($"Extension {name}: PostgreSQL does not go back from the version {present} to the version {version}.");
        }
    }

    /// <summary>They come last, because they react to the commands of the script.</summary>
    internal IEnumerable<MigrationCommand> GetEventTriggers()
    {
        foreach (var (reference, compared) in GetChanges(SpecificDatabaseObjectTypeNames.EventTrigger))
        {
            var name = SqlText.Quote(reference.Name);
            var creation = GetCreation(reference);
            var hasOtherText = compared is null || GetCreation(compared) != creation;
            if (hasOtherText && compared is not null)
                yield return MigrationCommand.Create($"Event trigger {name}, created again below", $"DROP EVENT TRIGGER {name};");
            if (hasOtherText)
                yield return MigrationCommand.Create($"Event trigger {name}", creation, new MigrationWarning("Only an administrator of the server can create it."));
            var isEnabled = Get(reference, PropertyNames.Enabled) != "No";
            if (isEnabled != (hasOtherText || Get(compared!, PropertyNames.Enabled) != "No"))
                yield return MigrationCommand.Create($"Event trigger {name} is {(isEnabled ? "enabled" : "disabled")} in the model", $"ALTER EVENT TRIGGER {name} {(isEnabled ? "ENABLE" : "DISABLE")};");
        }
    }

    private static string GetCreation(ISpecificDatabaseObject trigger)
    {
        var tags = Get(trigger, PropertyNames.OnlyFor)?.Split(", ").Select(SqlText.GetText);
        return $"CREATE EVENT TRIGGER {SqlText.Quote(trigger.Name)} ON {Get(trigger, PropertyNames.Event)}{(tags is null ? "" : $" WHEN TAG IN ({string.Join(", ", tags)})")} EXECUTE FUNCTION {Get(trigger, PropertyNames.Function)};";
    }

    #endregion
}
