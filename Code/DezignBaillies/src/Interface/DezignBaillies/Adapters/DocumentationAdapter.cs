using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Converts the documentation of a database into the overview and the sheets of the screen. An object is a table, a view, a procedure, a function or a specific object.</summary>
public class DocumentationAdapter(IDatabaseDocumentation documentation)
{
    /// <summary>The sheets are linked to each other, so all of them exist before their links.</summary>
    public DocumentationDto CreateDto()
    {
        var chapters = GetChapters();
        var sheets = new Dictionary<object, DocumentedObjectDto>(ReferenceEqualityComparer.Instance);
        foreach (var chapter in chapters)
            foreach (var item in chapter.Objects)
                sheets.Add(item, CreateSheet(item, chapter.DatabaseObjectType));
        foreach (var (item, sheet) in sheets)
            sheet.LinkLists = GetLinks(item).Select(list => KeyValuePair.Create(list.Title,
                (IList<DocumentedLinkDto>)list.Links.Select(link => new DocumentedLinkDto { Target = sheets[link.Target], Explanation = link.Explanation }).ToList())).ToList();
        return new DocumentationDto
        {
            DatabaseName = documentation.DatabaseName,
            Summary = GetSummary(chapters),
            Notices = GetNotices(),
            Chapters = chapters.Select(chapter => (chapter.Title, (IList<DocumentedObjectDto>)chapter.Objects.Select(item => sheets[item]).ToList())).ToList()
        };
    }

    private DocumentedObjectDto CreateSheet(object item, string databaseObjectType)
    {
        var sheet = new DocumentedObjectDto
        {
            Name = GetName(item),
            DatabaseObjectType = databaseObjectType,
            Properties = DocumentedObjectAdapter.GetProperties(item),
            Notices = DocumentedObjectAdapter.GetNotices(item, databaseObjectType),
            SqlText = DocumentedObjectAdapter.GetSqlText(item)
        };
        DocumentedObjectAdapter.TakeColumns(sheet, item, documentation.UniqueColumns);
        DocumentedObjectAdapter.TakeDetails(sheet, item, GetName);
        return sheet;
    }

    #region Database

    /// <summary>For example "SQL Server, 312 tables, 82 views".</summary>
    private string GetSummary(IList<(string Title, string DatabaseObjectType, IList<object> Objects)> chapters)
    {
        var counts = chapters.Select(chapter => chapter.Objects.Count == 1 ? $"1 {chapter.DatabaseObjectType}" : $"{chapter.Objects.Count} {DocumentedObjectAdapter.Uncapitalize(chapter.Title)}")
            .DefaultIfEmpty("no object");
        return string.Join(", ", documentation.DatabaseManagementSystem is { } type ? counts.Prepend(type) : counts);
    }

    /// <summary>All the objects of each type, in the order of their names. A type without object is absent.</summary>
    private IList<(string Title, string DatabaseObjectType, IList<object> Objects)> GetChapters()
    {
        var structure = documentation.Structure;
        IList<(string Title, string DatabaseObjectType, IEnumerable<object> Objects)> chapters = [
            ("Tables", "table", structure.Tables),
            ("Views", "view", structure.Views),
            ("Procedures", "procedure", structure.StoredProcedures),
            ("Functions", "function", structure.Functions),
            .. structure.SpecificDatabaseObjectReadings.Select(reading => (reading.SpecificDatabaseObjectTypePluralName, DocumentedObjectAdapter.Uncapitalize(reading.SpecificDatabaseObjectType),
                (IEnumerable<object>)GetObjects(reading)))];
        return chapters
            .Select(chapter => (chapter.Title, chapter.DatabaseObjectType, Objects: (IList<object>)chapter.Objects
                .OrderBy(GetName, StringComparer.InvariantCultureIgnoreCase).ThenBy(GetName, StringComparer.Ordinal).ToList()))
            .Where(chapter => chapter.Objects.Count > 0).ToList();
    }

    /// <summary>What is perhaps missing in the documentation.</summary>
    private IList<string> GetNotices()
    {
        var structure = documentation.Structure;
        var notices = structure.Readings.Values.Where(reading => reading.State == ReadingStateEnum.Partial)
            .Select(reading => $"The analysis could not read everything. {reading.Reason}".TrimEnd()).Distinct().ToList();

        // A structure saved by a version that did not know these objects has no reading for them.
        if (!structure.Readings.TryGetValue(StructureKindEnum.SpecificDatabaseObjects, out var specific) || specific.State == ReadingStateEnum.NotRead)
            notices.Add($"The objects that only this type of database has were not read. {specific?.Reason ?? "Analyze the database again to see them."}");

        // The same reason often hides several types of objects.
        notices.AddRange(structure.SpecificDatabaseObjectReadings.Where(reading => reading.State != ReadingStateEnum.Complete).GroupBy(reading => (reading.State, reading.Reason))
            .Select(readings => (readings.Key.State == ReadingStateEnum.NotRead ? "These objects were not read" : "The analysis could not read everything about these objects")
                + $": {GetNames(readings)}. {readings.Key.Reason}".TrimEnd()));
        if (structure.TextsError is { } error)
            notices.Add(error);
        if (documentation.ObjectsWithUnknownTables.Count is > 0 and var count)
            notices.Add($"The tables used by {DocumentedObjectAdapter.Count(count, "object")} are not known, so some uses may be missing.");
        return notices;
    }

    private static string GetNames(IEnumerable<ISpecificDatabaseObjectReading> readings) =>
        string.Join(", ", readings.Select(reading => DocumentedObjectAdapter.Uncapitalize(reading.SpecificDatabaseObjectTypePluralName)));

    private IEnumerable<ISpecificDatabaseObject> GetObjects(ISpecificDatabaseObjectReading reading) =>
        documentation.Structure.SpecificDatabaseObjects.Where(item => item.SpecificDatabaseObjectType == reading.SpecificDatabaseObjectType);

    #endregion

    #region Object

    /// <summary>Two tables can each have an object with the same name, so the name of the table completes it.</summary>
    private string GetName(object item) => item switch
    {
        ITable table => GetName(table.SchemaName, table.Name),
        IDependentObject source => GetName(source.SchemaName, source.Name),
        ISpecificDatabaseObject specific => GetName(specific.SchemaName, specific.Name) + (GetOwner(specific) is { } owner ? $" on {GetName(owner)}" : ""),
        _ => ""
    };

    private string GetName(string? schemaName, string name) => documentation.HasSeveralSchemas && schemaName is not null ? $"{schemaName}.{name}" : name;

    private static object? GetOwner(ISpecificDatabaseObject item) => (object?)item.Table ?? item.View;

    /// <summary>The objects linked to this one, by reason. A reason without object is absent.</summary>
    private IList<(string Title, IList<(object Target, string Explanation)> Links)> GetLinks(object item)
    {
        var links = new List<(string Title, IEnumerable<(object Target, string Explanation)> Links)>();
        if (item is ITable table)
        {
            links.Add(("Depends on", table.ForeignKeys.GroupBy(key => key.ReferencedTable).Select(keys => ((object)keys.Key, DocumentedObjectAdapter.GetKeyText(keys)))));
            links.Add(("Tables that need it", documentation.References[table].GroupBy(reference => reference.Source, reference => reference.ForeignKey)
                .Select(keys => ((object)keys.Key, DocumentedObjectAdapter.GetKeyText(keys)))));
            links.Add(("Used in SQL by", documentation.Users[table]
                .Select(user => ((object)user.Source, DocumentedObjectAdapter.GetDatabaseObjectType(user.Source) + (user.Through is { } through ? $", through {GetName(through)}" : "")))));
        }
        if (item is IDependentObject { Dependencies: { } used })
            links.Add(("Uses", used.Tables.Concat<object>(used.Views).Concat(used.StoredProcedures).Concat(used.Functions).Select(target => (target, DocumentedObjectAdapter.GetDatabaseObjectType(target)))));
        if (item is ISpecificDatabaseObject specific && GetOwner(specific) is { } owner)
            links.Add(("Belongs to", [(owner, DocumentedObjectAdapter.GetDatabaseObjectType(owner))]));
        if (item is ITable or IView)
            links.AddRange(documentation.Structure.SpecificDatabaseObjectReadings.Select(reading => (reading.SpecificDatabaseObjectTypePluralName,
                GetObjects(reading).Where(part => GetOwner(part) == item).Select(part => ((object)part, "")))));

        return links.Select(list => (list.Title, Links: (IList<(object Target, string Explanation)>)list.Links.OrderBy(link => GetName(link.Target), StringComparer.InvariantCultureIgnoreCase).ToList()))
            .Where(list => list.Links.Count > 0).ToList();
    }

    #endregion
}
