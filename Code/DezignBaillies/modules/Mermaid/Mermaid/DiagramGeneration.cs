using System.Text;
using System.Text.Json;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace Mermaid;

public class DiagramGeneration : IDiagramGeneration
{
    public object? GetSettingsPage(string settingsJson) => null;

    public Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds,
        IDictionary<IColumn, string> columnIds, IDiagramOptions options, string settingsJson)
    {
        var tables = structure.Schemas.SelectMany(schema => schema.Tables).ToList();
        var qualify = structure.Schemas.Count(schema => schema.Tables.Count > 0) > 1;
        var ids = tables.ToDictionary(table => table, table => EntityId(tableIds[table]));
        var output = new StringBuilder("erDiagram\n");
        output.AppendLine(options.Layout == DiagramLayoutEnum.Vertical ? "    direction TB" : "    direction LR");
        if (!options.ShowTypes)
            output.AppendLine("    %% hide-types");

        foreach (var table in tables)
        {
            var title = qualify ? $"{table.SchemaName}.{table.Name}" : table.Name;
            output.Append($"    {ids[table]}[\"{Label(title)}\"]");
            if (table.Columns.Count == 0)
            {
                output.AppendLine();
                continue;
            }

            output.AppendLine(" {");
            var foreign = table.ForeignKeys.SelectMany(key => key.ColumnPairs).Select(pair => pair.SourceColumn).ToHashSet();
            var unique = table.UniqueConstraints.SelectMany(key => key.Columns).ToHashSet();
            var names = new HashSet<string>();
            var labels = new Dictionary<string, string[]>();
            foreach (var column in table.Columns)
            {
                var keys = new List<string>();
                if (table.PrimaryKey?.Columns.Contains(column) == true)
                    keys.Add("PK");
                if (foreign.Contains(column))
                    keys.Add("FK");
                if (unique.Contains(column))
                    keys.Add("UK");

                WriteAttribute(output, column, options.ShowTypes, names, keys, labels);
            }
            output.AppendLine("    }");
            // Keep SQL labels separate: both the name and the type may need escaping in the same row.
            if (labels.Count > 0)
                output.AppendLine($"    %% labels {ids[table]} {JsonSerializer.Serialize(labels)}");
            // Mermaid has no attribute IDs. Map visible rows to stable host IDs.
            foreach (var (index, column) in table.Columns.Index())
                output.AppendLine($"    %% column {ids[table]} {index + 1} {Label(columnIds[column])}");
        }

        foreach (var table in tables)
        {
            foreach (var key in table.ForeignKeys)
            {
                if (ids.TryGetValue(key.ReferencedTable, out var parent))
                    WriteRelationship(output, parent, ids[table], table, key);
            }
        }
        return Task.FromResult(output.ToString());
    }

    private static void WriteAttribute(StringBuilder output, IColumn column, bool showTypes,
        ISet<string> names, IList<string> keys, IDictionary<string, string[]> labels)
    {
        var stem = Token(column.Name, "column");
        var name = stem;
        for (var suffix = 2; !names.Add(name); suffix++)
            name = $"{stem}_{suffix}";

        // ER syntax requires a type even when the user hides SQL types.
        var type = showTypes ? Token(column.DataType, "unknown") : "column";
        var details = new List<string>();
        if (name != column.Name)
            details.Add(column.Name);
        if (showTypes && type != column.DataType)
            details.Add(column.DataType);

        output.Append($"        {type} {name}");
        if (keys.Count > 0)
            output.Append(' ').Append(string.Join(", ", keys));
        if (details.Count > 0)
        {
            labels[name] = showTypes ? [column.Name, column.DataType] : [column.Name];
            output.Append($" \"{Label(string.Join(" / ", details))}\"");
        }
        output.AppendLine();
    }

    private static void WriteRelationship(StringBuilder output, string parent, string child, ITable table, IForeignKey key)
    {
        var columns = key.ColumnPairs.Select(pair => pair.SourceColumn).ToHashSet();
        var primary = table.PrimaryKey?.Columns;
        var identifying = columns.Count > 0 && primary is not null && columns.IsSubsetOf(primary);
        var single = (primary is { Count: > 0 } && columns.IsSupersetOf(primary))
            || table.UniqueConstraints.Any(rule => rule.Columns.Count > 0 && columns.IsSupersetOf(rule.Columns));
        var left = columns.Any(column => column.IsNullable) ? "|o" : "||";
        var line = identifying ? "--" : "..";
        var right = single ? "o|" : "o{";
        var label = string.IsNullOrWhiteSpace(key.Name)
            ? string.Join(", ", key.ColumnPairs.Select(pair => pair.SourceColumn.Name))
            : key.Name;
        output.AppendLine($"    {parent} {left}{line}{right} {child} : \"{Label(label)}\"");
    }

    private static string EntityId(string id) =>
        id.StartsWith("table", StringComparison.Ordinal) && id.Length > 5 && id.Skip(5).All(char.IsAsciiDigit)
            ? id : "entity" + Convert.ToHexString(Encoding.UTF8.GetBytes(id));

    private static string Token(string value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;
        var token = new string(value.Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
        return char.IsAsciiLetter(token[0]) ? token : $"{fallback}_{token}";
    }

    private static string Label(string value) =>
        string.Concat(value.Select(c => char.IsControl(c) ? " " : c is '"' or '<' or '>' or '#' or '%' or '\\'
            ? $"#{(int)c};" : c.ToString()));
}
