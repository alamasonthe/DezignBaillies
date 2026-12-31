using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Documentation;

/// <summary>Writes one sheet for each object of a structure. The sheets are linked to each other, so all of them exist before their content.</summary>
/// <param name="users">What uses each table, even through other objects.</param>
internal class SheetWriter(IDictionary<ITable, IList<ITableUser>> users)
{
    private IDictionary<object, IObjectSheet> Sheets { get; set; } = new Dictionary<object, IObjectSheet>(ReferenceEqualityComparer.Instance);

    internal IList<IDocumentationChapter> CreateChapters(IDatabaseStructure structure)
    {
        var schemas = structure.Schemas;
        var tables = schemas.SelectMany(schema => schema.Tables).ToList();
        var objects = schemas.SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions)).ToList();
        var hasSeveralSchemas = tables.Select(table => table.SchemaName).Concat(objects.Select(item => item.SchemaName))
            .Concat(structure.SpecificKinds.SelectMany(kind => kind.Objects).Select(item => item.SchemaName).Where(name => name.Length > 0)).Distinct().Count() > 1;
        string GetName(string schemaName, string name) => hasSeveralSchemas && schemaName.Length > 0 ? $"{schemaName}.{name}" : name;

        foreach (var table in tables)
            Sheets.Add(table, new ObjectSheet { Name = GetName(table.SchemaName, table.Name), Kind = "table" });
        foreach (var item in objects)
            Sheets.Add(item, new ObjectSheet { Name = GetName(item.SchemaName, item.Name), Kind = GetKind(item) });

        // A table is referenced by its own foreign keys too, for example an employee and their manager.
        var references = tables.SelectMany(table => table.ForeignKeys, (table, key) => (Table: table, Key: key)).ToLookup(item => item.Key.ReferencedTable);
        foreach (var table in tables)
            Write(table, references[table].ToLookup(item => item.Table, item => item.Key));
        foreach (var item in objects)
            Write(item);

        var chapters = Sheets.Values.GroupBy(sheet => sheet.Kind)
            .OrderBy(chapter => Array.IndexOf(["table", "view", "procedure", "function"], chapter.Key))
            .Select(chapter => CreateChapter(DocumentationText.Capitalize(DocumentationText.GetPlural(chapter.Key)), chapter))
            .ToList();

        // The kinds that only this type of database has come after the other ones, in the order of its analysis.
        chapters.AddRange(structure.SpecificKinds.Where(kind => kind.Objects.Count > 0)
            .Select(kind => CreateChapter(kind.PluralName, WriteSpecificObjects(kind, GetName).ToList())));
        return chapters;
    }

    private static IDocumentationChapter CreateChapter(string title, IEnumerable<IObjectSheet> sheets) => new DocumentationChapter
    {
        Title = title,
        Sheets = sheets.OrderBy(sheet => sheet.Name, StringComparer.InvariantCultureIgnoreCase).ThenBy(sheet => sheet.Name, StringComparer.Ordinal).ToList()
    };

    private static string GetKind(IDependentObject item) => item switch
    {
        IView => "view",
        IFunction => "function",
        _ => "procedure"
    };

    #region Tables

    private void Write(ITable table, ILookup<ITable, IForeignKey> references)
    {
        var sheet = Sheets[table];
        TakeFields(sheet, table.Columns.Select(column => CreateField(table, column)));

        var links = table.ForeignKeys.GroupBy(key => key.ReferencedTable).Select(keys => CreateLink(keys.Key, GetColumnText(keys)));
        AddLinks(sheet, "Depends on", links);
        AddLinks(sheet, "Tables that need it", references.Select(keys => CreateLink(keys.Key, GetColumnText(keys))));
        AddLinks(sheet, "Used in SQL by", (users.TryGetValue(table, out var tableUsers) ? tableUsers : []).Select(user =>
            CreateLink(user.Source, user.Through is null ? GetKind(user.Source) : $"{GetKind(user.Source)}, through {Sheets[user.Through].Name}")));

        TakeDetails(sheet, [.. table.SpecificProperties.Select(property => new SheetDetail { Kind = "Table detail", Name = property.Name, Explanation = GetValue(property) }),
            .. CreateKeyDetails(table), .. table.Indexes.Select(CreateDetail), .. table.UniqueConstraints.Select(CreateDetail),
            .. table.CheckConstraints.Select(CreateDetail), .. table.Triggers.Select(CreateDetail),
            .. table.Columns.Where(column => column.SpecificProperties.Count > 0)
                .Select(column => new SheetDetail { Kind = "Field detail", Name = column.Name, Explanation = AddProperties("", column) })]);
    }

    private static SheetField CreateField(ITable table, IColumn column)
    {
        var isPrimaryKey = table.PrimaryKey?.Columns.Contains(column) == true;
        var isLink = table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column));
        var rules = new List<string>();
        if (isPrimaryKey)
            rules.Add("primary key");
        if (isLink)
            rules.Add("link");
        if (column.IsComputed)
            rules.Add(column.ComputedExpression is { } expression ? $"computed: {DocumentationText.GetExpression(expression)}" : "computed");
        else if (!isPrimaryKey)
            rules.Add(column.IsNullable ? "optional" : "required");
        if (IsUnique(table, column))
            rules.Add("unique");
        if (column.IsAutoIncrement)
            rules.Add("automatic number");
        else if (column.DefaultExpression is { } value)
            rules.Add($"default {DocumentationText.GetExpression(value)}");

        return new SheetField
        {
            Name = column.Name,
            DataType = column.DataType,
            Rules = DocumentationText.Capitalize(string.Join(", ", rules)),
            IsKey = isPrimaryKey || isLink
        };
    }

    // Several columns are only unique together, and a filtered index leaves some rows aside.
    private static bool IsUnique(ITable table, IColumn column) =>
        table.UniqueConstraints.Any(constraint => constraint.Columns.Count == 1 && constraint.Columns[0] == column)
        || table.Indexes.Any(index => index.IsUnique && !index.IsFiltered && index.Columns.Count == 1 && index.Columns[0].Column == column);

    private static string GetColumnText(IEnumerable<IForeignKey> keys)
    {
        var names = keys.Select(key => string.Join(", ", key.ColumnPairs.Select(pair => pair.SourceColumn.Name))).Where(name => name.Length > 0).ToList();
        return names.Count == 0 ? "" : $"by {string.Join(" and by ", names)}";
    }

    // The fields already say which ones are in a key. Only the characteristics that depend on the type of database are missing.
    private IEnumerable<ISheetDetail> CreateKeyDetails(ITable table)
    {
        if (table.PrimaryKey is { SpecificProperties.Count: > 0 } primaryKey)
            yield return new SheetDetail { Kind = "Primary key", Name = primaryKey.Name ?? "", Explanation = AddProperties("", primaryKey) };
        foreach (var key in table.ForeignKeys.Where(key => key.SpecificProperties.Count > 0))
            yield return new SheetDetail { Kind = "Foreign key", Name = key.Name ?? "", Explanation = AddProperties($"to {Sheets[key.ReferencedTable].Name}", key) };
    }

    #endregion

    #region Views, procedures and functions

    private void Write(IDependentObject item)
    {
        var sheet = Sheets[item];
        sheet.SqlText = item.Definition ?? "";
        if (item is IView view)
        {
            TakeFields(sheet, view.Columns.Select(column => new SheetField { Name = column.Name, DataType = column.DataType }));
            TakeDetails(sheet, [.. view.Indexes.Select(CreateDetail), .. view.Triggers.Select(CreateDetail)]);
        }
        else if (item is IStoredProcedure procedure)
        {
            sheet.FieldTitle = "Parameter";
            TakeFields(sheet, procedure.Parameters.Select(parameter => new SheetField
            {
                Name = parameter.Name,
                DataType = parameter.DataType,
                Rules = parameter.Direction switch
                {
                    ParameterDirectionEnum.Output => "Output",
                    ParameterDirectionEnum.InputOutput => "Input and output",
                    _ => "Input"
                }
            }));
        }
        else
            sheet.Notices.Add("The analysis does not read the parameters of the functions.");

        if (item.Definition is null)
            sheet.Notices.Add($"The SQL text of this {sheet.Kind} cannot be read.");
        if (item.Dependencies is { } dependencies)
            AddLinks(sheet, "Uses", dependencies.Tables.Select(table => CreateLink(table, "table"))
                .Concat(dependencies.Views.Concat<IDependentObject>(dependencies.StoredProcedures).Concat(dependencies.Functions)
                    .Select(used => CreateLink(used, GetKind(used)))));
        else
            sheet.Notices.Add($"What this {sheet.Kind} uses is not known. {item.DependenciesError ?? "Analyze the database again to read it."}");
    }

    #endregion

    #region Objects that only some types of databases have

    private IEnumerable<IObjectSheet> WriteSpecificObjects(ISpecificKind kind, Func<string, string, string> getName)
    {
        var owned = new List<(IObjectSheet Owner, IObjectSheet Sheet)>();
        foreach (var item in kind.Objects)
        {
            var name = getName(item.SchemaName, item.Name);
            var sheet = new ObjectSheet { Name = name, Kind = DocumentationText.Uncapitalize(kind.Name), SqlText = item.Definition ?? "" };
            sheet.Properties = item.Properties.Select(ISheetProperty (property) =>
                new SheetProperty { Name = property.Name, Value = GetValue(property) }).ToList();
            if (!item.IsDefinitionReadable)
                sheet.Notices.Add($"The SQL text of this {sheet.Kind} cannot be read.");

            // Two tables can each have an object with the same name.
            if (((object?)item.Table ?? item.View) is { } owner)
            {
                sheet.Name = $"{name} on {Sheets[owner].Name}";
                AddLinks(sheet, "Belongs to", [CreateLink(owner, Sheets[owner].Kind)]);
                owned.Add((Sheets[owner], sheet));
            }
            yield return sheet;
        }

        foreach (var sheets in owned.GroupBy(item => item.Owner, item => item.Sheet))
            AddLinks(sheets.Key, kind.PluralName, sheets.Select(sheet => new SheetLink { Target = sheet }));
    }

    #endregion

    #region Parts of a sheet

    private static void TakeFields(IObjectSheet sheet, IEnumerable<SheetField> fields)
    {
        sheet.Fields = fields.ToList<ISheetField>();
        sheet.HasRules = sheet.Fields.Any(field => field.Rules.Length > 0);
        sheet.FieldCountText = sheet.Fields.Count == 0 ? "" : DocumentationText.Count(sheet.Fields.Count, sheet.FieldTitle.ToLowerInvariant());
    }

    private SheetLink CreateLink(object target, string explanation) => new() { Target = Sheets[target], Explanation = explanation };

    private static void AddLinks(IObjectSheet sheet, string title, IEnumerable<SheetLink> links)
    {
        var sorted = links.OrderBy(link => link.Target.Name, StringComparer.InvariantCultureIgnoreCase).ToList<ISheetLink>();
        if (sorted.Count > 0)
            sheet.LinkLists.Add(new SheetLinkList { Title = title, Links = sorted });
    }

    private static void TakeDetails(IObjectSheet sheet, IList<ISheetDetail> details)
    {
        sheet.TechnicalDetails = details;
        sheet.TechnicalDetailsText = string.Join(", ", details.GroupBy(detail => detail.Kind)
            .Select(kind => DocumentationText.Count(kind.Count(), kind.Key.ToLowerInvariant())));
    }

    private static string GetValue(ISpecificProperty property) => property.IsReadable ? property.Value ?? "" : "not given by the database";

    /// <summary>Completes an explanation with the characteristics that the other types of databases may not have.</summary>
    private static string AddProperties(string explanation, ISpecificDetails owner) =>
        string.Join("; ", owner.SpecificProperties.Select(property => $"{DocumentationText.Uncapitalize(property.Name)}: {GetValue(property)}").Prepend(explanation).Where(part => part.Length > 0));

    private static SheetDetail CreateDetail(IIndex index)
    {
        var parts = new List<string>();
        if (index.IsUnique)
            parts.Add("unique");
        if (index.Columns.Count > 0)
            parts.Add($"on {string.Join(", ", index.Columns.Select(GetColumnText))}");
        if (index.IsFiltered)
            parts.Add(index.FilterExpression is { } filter ? $"only where {DocumentationText.GetExpression(filter)}" : "only for some rows");
        return new SheetDetail { Kind = "Index", Name = index.Name, Explanation = AddProperties(string.Join(", ", parts), index) };
    }

    private static string GetColumnText(IIndexColumn item) =>
        $"{item.Column?.Name ?? (item.Expression is { } sql ? DocumentationText.GetExpression(sql) : "an expression")}{(item.IsDescending ? " descending" : "")}";

    private static SheetDetail CreateDetail(IUniqueConstraint constraint) => new()
    {
        Kind = "Unique constraint",
        Name = constraint.Name ?? "",
        Explanation = AddProperties($"on {string.Join(", ", constraint.Columns.Select(column => column.Name))}", constraint)
    };

    private static SheetDetail CreateDetail(ICheckConstraint constraint) => new()
    {
        Kind = "Check",
        Name = constraint.Name ?? "",
        Explanation = AddProperties(constraint.Expression is { } expression ? DocumentationText.GetExpression(expression) : "", constraint)
    };

    private static SheetDetail CreateDetail(ITrigger trigger)
    {
        var timing = trigger.Timing switch
        {
            TriggerTimingEnum.Before => "before ",
            TriggerTimingEnum.After => "after ",
            TriggerTimingEnum.InsteadOf => "instead of ",
            _ => ""
        };
        var text = trigger.Events.Count == 0 ? "" : $"{timing}{string.Join(" or ", trigger.Events.Select(item => item.ToString().ToLowerInvariant()))}";
        return new SheetDetail { Kind = "Trigger", Name = trigger.Name, Explanation = trigger.IsEnabled ? text : string.Join(", ", new[] { text, "disabled" }.Where(part => part.Length > 0)) };
    }

    #endregion
}
