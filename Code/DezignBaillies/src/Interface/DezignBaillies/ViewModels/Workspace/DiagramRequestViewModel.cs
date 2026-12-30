using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>Everything that decides what a diagram contains and how it looks, at the moment when it is requested.</summary>
public class DiagramRequestViewModel
{
    public required IDatabaseStructure Structure { get; set; }

    /// <summary>The chosen table, view, procedure, function or perspective, or null.</summary>
    public ListItemViewModel? Item { get; set; }

    /// <summary>The explored tables, or null for the entire database.</summary>
    public IExploration? Exploration { get; set; }

    public required IDiagramOptions Options { get; set; }

    /// <summary>The choice of the user, even when the content cannot follow it.</summary>
    public required ColumnDisplayViewModel ColumnDisplay { get; set; }

    public required IDiagramContent Content { get; set; }

    /// <summary>The columns of the diagram by their identifier.</summary>
    public IDictionary<string, (string SchemaName, string TableName, string ColumnName)> GetColumnNames() =>
        Content.TableIds.Keys.SelectMany(table => table.Columns, (table, column) => (Id: Content.ColumnIds[column], Name: (table.SchemaName, table.Name, column.Name)))
            .ToDictionary(item => item.Id, item => item.Name);

    /// <summary>The kinds of marks that the diagram contains and that the user wants to see.</summary>
    public IList<ColumnMarkEnum> GetShownMarks() => Options.Marks.Where(Content.ColumnMarks.ContainsKey).ToList();

    /// <summary>Whether the diagram of the other request is the same one, from the same structure.</summary>
    public bool HasSameLook(DiagramRequestViewModel other) => Structure == other.Structure && Options == other.Options && HasSameDrawing(other);

    /// <summary>Whether both contents give the same drawing, except the marks inside the space reserved for them.</summary>
    public bool HasSameDrawing(DiagramRequestViewModel other) =>
        Content.TableIds.Values.ToHashSet().SetEquals(other.Content.TableIds.Values)
        && GetShownMarks().SequenceEqual(Options.Marks.Where(other.Content.ColumnMarks.ContainsKey))
        && GetColumnNames().Keys.ToHashSet().SetEquals(other.GetColumnNames().Keys);

    /// <summary>Whether the same columns can have a mark in both contents.</summary>
    public bool HasSameMarkedColumns(DiagramRequestViewModel other) =>
        Content.ColumnMarks.Count == other.Content.ColumnMarks.Count
        && Content.ColumnMarks.All(mark => other.Content.ColumnMarks.TryGetValue(mark.Key, out var columns) && mark.Value.Keys.ToHashSet().SetEquals(columns.Keys));
}
