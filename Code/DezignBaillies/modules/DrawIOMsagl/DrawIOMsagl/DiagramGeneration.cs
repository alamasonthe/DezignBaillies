using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DrawIOMsagl;

public class DiagramGeneration : IDiagramGeneration
{
    public object? GetSettingsPage(string settingsJson) => null;

    public Task<string> GenerateDiagramAsync(IDatabaseStructure structure, IDictionary<ITable, string> tableIds,
        IDictionary<IColumn, string> columnIds, IDiagramOptions options, string settingsJson)
    {
        var settings = DrawIOSettings.Parse(settingsJson);
        var boxes = CreateBoxes(structure, options);
        var links = CreateLinks(boxes);

        TitleEnds.Reserve(links);
        new TablePlacement(settings.TableSpacing, options.Layout).Place(boxes, links);
        if (settings.LinkStyle != LinkStyleEnum.Straight)
            new LinkRouting(settings.TableSpacing).Route(boxes, links);
        else
            TitleEnds.Spread(links);

        return Task.FromResult(new DrawIOWriter(settings).Write(boxes, links, tableIds, columnIds));
    }

    private static IList<TableBox> CreateBoxes(IDatabaseStructure structure, IDiagramOptions options)
    {
        var showSchema = structure.Schemas.Count(schema => schema.Tables.Count > 0) > 1;
        return structure.Schemas
            .SelectMany(schema => schema.Tables)
            .Select(table => new TableBox(table, showSchema ? $"{table.SchemaName}.{table.Name}" : table.Name, options))
            .ToList();
    }

    private static IList<TableLink> CreateLinks(IList<TableBox> boxes)
    {
        var boxesByTable = boxes.ToDictionary(box => box.Table);
        return boxes
            .SelectMany(box => box.Table.ForeignKeys.Where(key => boxesByTable.ContainsKey(key.ReferencedTable)).Select(key => new TableLink
            {
                Source = box,
                Target = boxesByTable[key.ReferencedTable],
                SourceColumn = key.ColumnPairs.FirstOrDefault().SourceColumn,
                TargetColumn = key.ColumnPairs.FirstOrDefault().ReferencedColumn
            }))
            .ToList();
    }
}
