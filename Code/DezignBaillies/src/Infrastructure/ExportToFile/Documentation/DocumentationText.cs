using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;

namespace ExportToFile.Documentation;

/// <summary>Says in words what the exported files contain, whatever their format. An object is a table, a view, a procedure, a function or an object of a specific kind.</summary>
internal class DocumentationText(IDatabaseDocumentation documentation)
{
    #region Database

    /// <summary>For example "SQL Server, 312 tables, 82 views".</summary>
    internal string GetSummary()
    {
        var counts = GetChapters().Select(chapter => chapter.Objects.Count == 1 ? $"1 {chapter.ObjectType}" : $"{chapter.Objects.Count} {ObjectText.Uncapitalize(chapter.Title)}")
            .DefaultIfEmpty("no object");
        return string.Join(", ", documentation.DatabaseType is { } type ? counts.Prepend(type) : counts);
    }

    /// <summary>All the objects of each type, in the order of their names. A type without object is absent.</summary>
    internal IList<(string Title, string ObjectType, IList<object> Objects)> GetChapters()
    {
        var schemas = documentation.Structure.Schemas;
        IList<(string Title, string ObjectType, IEnumerable<object> Objects)> chapters = [
            ("Tables", "table", schemas.SelectMany(schema => schema.Tables)),
            ("Views", "view", schemas.SelectMany(schema => schema.Views)),
            ("Procedures", "procedure", schemas.SelectMany(schema => schema.StoredProcedures)),
            ("Functions", "function", schemas.SelectMany(schema => schema.Functions)),
            .. documentation.Structure.SpecificKinds.Select(kind => (kind.PluralName, ObjectText.Uncapitalize(kind.Name), (IEnumerable<object>)kind.Objects))];
        return chapters
            .Select(chapter => (chapter.Title, chapter.ObjectType, Objects: (IList<object>)chapter.Objects
                .OrderBy(GetName, StringComparer.InvariantCultureIgnoreCase).ThenBy(GetName, StringComparer.Ordinal).ToList()))
            .Where(chapter => chapter.Objects.Count > 0).ToList();
    }

    /// <summary>The specific kinds without object. One that was not entirely read is in the notices instead.</summary>
    internal string GetAbsentText()
    {
        var kinds = documentation.Structure.SpecificKinds.Where(kind => kind.Objects.Count == 0 && kind.Reading.State == ReadingStateEnum.Complete).ToList();
        return kinds.Count == 0 ? "" : $"None in this database: {GetNames(kinds)}";
    }

    /// <summary>What is perhaps missing in the documentation.</summary>
    internal IList<string> GetNotices()
    {
        var structure = documentation.Structure;
        var notices = structure.Readings.Values.Where(reading => reading.State == ReadingStateEnum.Partial)
            .Select(reading => $"The analysis could not read everything. {reading.Reason}".TrimEnd()).Distinct().ToList();

        // A structure saved by a version that did not know these objects has no reading for them.
        if (!structure.Readings.TryGetValue(StructureKindEnum.SpecificObjects, out var specific) || specific.State == ReadingStateEnum.NotRead)
            notices.Add($"The objects that only this type of database has were not read. {specific?.Reason ?? "Analyze the database again to see them."}");

        // The same reason often hides several kinds of objects.
        notices.AddRange(structure.SpecificKinds.Where(kind => kind.Reading.State != ReadingStateEnum.Complete).GroupBy(kind => (kind.Reading.State, kind.Reading.Reason))
            .Select(kinds => (kinds.Key.State == ReadingStateEnum.NotRead ? "These objects were not read" : "The analysis could not read everything about these objects")
                + $": {GetNames(kinds)}. {kinds.Key.Reason}".TrimEnd()));
        if (structure.TextsError is { } error)
            notices.Add(error);
        if (documentation.ObjectsWithUnknownTables.Count is > 0 and var count)
            notices.Add($"The tables used by {ObjectText.Count(count, "object")} are not known, so some uses may be missing.");
        return notices;
    }

    private static string GetNames(IEnumerable<ISpecificKind> kinds) => string.Join(", ", kinds.Select(kind => ObjectText.Uncapitalize(kind.PluralName)));

    #endregion

    #region Object

    /// <summary>Two tables can each have an object with the same name, so the name of the table completes it.</summary>
    internal string GetName(object item) => item switch
    {
        ITable table => GetName(table.SchemaName, table.Name),
        IDependentObject source => GetName(source.SchemaName, source.Name),
        ISpecificObject specific => GetName(specific.SchemaName, specific.Name) + (GetOwner(specific) is { } owner ? $" on {GetName(owner)}" : ""),
        _ => ""
    };

    private string GetName(string schemaName, string name) => documentation.HasSeveralSchemas && schemaName.Length > 0 ? $"{schemaName}.{name}" : name;

    private static object? GetOwner(ISpecificObject item) => (object?)item.Table ?? item.View;

    internal IList<(string Name, string DataType, string Rules, bool IsKey)> GetColumns(object item) => item switch
    {
        ITable table => table.Columns.Select(column => (column.Name, column.DataType, ObjectText.GetRules(table, column, documentation.UniqueColumns.Contains(column)), ObjectText.IsKey(table, column))).ToList(),
        IView view => view.Columns.Select(column => (column.Name, column.DataType, "", false)).ToList(),
        IStoredProcedure procedure => procedure.Parameters.Select(parameter => (parameter.Name, parameter.DataType, ObjectText.GetDirection(parameter), false)).ToList(),
        _ => []
    };

    internal IList<(string Category, string Name, string Explanation)> GetDetails(object item) => item switch
    {
        ITable table => ObjectText.GetDetails(table, GetName),
        IView view => ObjectText.GetDetails(view),
        _ => []
    };

    /// <summary>The objects linked to this one, by reason. A reason without object is absent.</summary>
    internal IList<(string Title, IList<(object Target, string Explanation)> Links)> GetLinks(object item)
    {
        var links = new List<(string Title, IEnumerable<(object Target, string Explanation)> Links)>();
        if (item is ITable table)
        {
            links.Add(("Depends on", table.ForeignKeys.GroupBy(key => key.ReferencedTable).Select(keys => ((object)keys.Key, ObjectText.GetKeyText(keys)))));
            links.Add(("Tables that need it", documentation.References[table].GroupBy(reference => reference.Source, reference => reference.ForeignKey)
                .Select(keys => ((object)keys.Key, ObjectText.GetKeyText(keys)))));
            links.Add(("Used in SQL by", documentation.Users[table]
                .Select(user => ((object)user.Source, ObjectText.GetObjectType(user.Source) + (user.Through is { } through ? $", through {GetName(through)}" : "")))));
        }
        if (item is IDependentObject { Dependencies: { } used })
            links.Add(("Uses", used.Tables.Concat<object>(used.Views).Concat(used.StoredProcedures).Concat(used.Functions).Select(target => (target, ObjectText.GetObjectType(target)))));
        if (item is ISpecificObject specific && GetOwner(specific) is { } owner)
            links.Add(("Belongs to", [(owner, ObjectText.GetObjectType(owner))]));
        if (item is ITable or IView)
            links.AddRange(documentation.Structure.SpecificKinds.Select(kind => (kind.PluralName, kind.Objects.Where(part => GetOwner(part) == item).Select(part => ((object)part, "")))));

        return links.Select(list => (list.Title, Links: (IList<(object Target, string Explanation)>)list.Links.OrderBy(link => GetName(link.Target), StringComparer.InvariantCultureIgnoreCase).ToList()))
            .Where(list => list.Links.Count > 0).ToList();
    }

    #endregion
}
