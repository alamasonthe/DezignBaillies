using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using DezignBaillies.Contracts.Structure;

namespace DrawIOMsagl;

/// <summary>Writes the boxes and the links in an uncompressed draw.io file.</summary>
internal class DrawIOWriter(DrawIOSettings settings)
{
    private static string PageId { get; set; } = "1";

    private static string TableStyle { get; set; } =
        "shape=table;container=1;collapsible=0;childLayout=tableLayout;fixedRows=1;rowLines=0;"
        + "fontStyle=1;align=center;resizeLast=1;fillColor=#dae8fc;strokeColor=#6c8ebf;swimlaneFillColor=default;";

    private static string RowStyle { get; set; } =
        "shape=tableRow;horizontal=0;startSize=0;swimlaneHead=0;swimlaneBody=0;fillColor=none;collapsible=0;"
        + "dropTarget=0;points=[[0,0.5],[1,0.5]];portConstraint=eastwest;top=0;left=0;right=0;bottom=0;";

    private static string CellStyle { get; set; } =
        "shape=partialRectangle;connectable=0;fillColor=none;top=0;left=0;bottom=0;right=0;overflow=hidden;"
        + "align=left;spacingLeft=6;";

    internal string Write(IList<TableBox> boxes, IList<TableLink> links, IDictionary<ITable, string> tableIds, IDictionary<IColumn, string> columnIds)
    {
        var root = new XElement("root",
            new XElement("mxCell", new XAttribute("id", "0")),
            new XElement("mxCell", new XAttribute("id", PageId), new XAttribute("parent", "0")));

        foreach (var box in boxes)
            root.Add(CreateTable(box, tableIds[box.Table], columnIds));
        foreach (var (index, link) in links.Index())
            root.Add(CreateLink(link, $"link{index + 1}", tableIds, columnIds));

        return new XElement("mxfile",
            new XElement("diagram", new XAttribute("id", "database"), new XAttribute("name", "Database"),
                new XElement("mxGraphModel", new XAttribute("page", "0"), new XAttribute("grid", "1"), root))).ToString();
    }

    private static IEnumerable<XElement> CreateTable(TableBox box, string tableId, IDictionary<IColumn, string> columnIds)
    {
        yield return CreateShape(tableId, PageId, box.Title, $"{TableStyle}startSize={box.TitleHeight.ToString(CultureInfo.InvariantCulture)};", box.X, box.Y, box.Width, box.Height);

        foreach (var (index, column) in box.Table.Columns.Index())
        {
            var rowId = columnIds[column];
            yield return CreateShape(rowId, tableId, "", RowStyle,
                0, box.TitleHeight + index * TableBox.RowHeight, box.Width, TableBox.RowHeight);
            yield return CreateShape($"{rowId}.key", rowId, box.GetKeyText(column), CellStyle,
                0, 0, box.KeyWidth, TableBox.RowHeight);
            yield return CreateShape($"{rowId}.name", rowId, column.Name, CellStyle,
                box.KeyWidth, 0, box.NameWidth, TableBox.RowHeight);
            if (box.TypeWidth > 0)
                yield return CreateShape($"{rowId}.type", rowId, column.DataType, CellStyle,
                    box.KeyWidth + box.NameWidth, 0, box.TypeWidth, TableBox.RowHeight);
        }
    }

    private static XElement CreateShape(string id, string parentId, string text, string style,
        double x, double y, double width, double height)
    {
        return new XElement("mxCell", new XAttribute("id", id), new XAttribute("value", RemoveInvalidCharacters(text)),
            new XAttribute("style", style), new XAttribute("vertex", "1"), new XAttribute("parent", parentId),
            new XElement("mxGeometry", new XAttribute("x", x), new XAttribute("y", y),
                new XAttribute("width", width), new XAttribute("height", height), new XAttribute("as", "geometry")));
    }

    // The path was found from the foreign key, but the arrow goes from the referenced key to the foreign key.
    private XElement CreateLink(TableLink link, string id, IDictionary<ITable, string> tableIds, IDictionary<IColumn, string> columnIds)
    {
        var geometry = new XElement("mxGeometry", new XAttribute("relative", "1"), new XAttribute("as", "geometry"));
        if (link.Bends.Count > 0)
            geometry.Add(new XElement("Array", new XAttribute("as", "points"),
                link.Bends.Reverse().Select(point => new XElement("mxPoint", new XAttribute("x", point.X), new XAttribute("y", point.Y)))));

        return new XElement("mxCell", new XAttribute("id", id), new XAttribute("style", GetLinkStyle(link)),
            new XAttribute("edge", "1"), new XAttribute("parent", PageId),
            new XAttribute("source", GetEndId(link.Target, link.TargetColumn, tableIds, columnIds)),
            new XAttribute("target", GetEndId(link.Source, link.ReferencingColumn, tableIds, columnIds)), geometry);
    }

    private static string GetEndId(TableBox box, IColumn? column, IDictionary<ITable, string> tableIds, IDictionary<IColumn, string> columnIds) =>
        box.HasRow(column) ? columnIds[column!] : tableIds[box.Table];

    private string GetLinkStyle(TableLink link)
    {
        var path = settings.LinkStyle switch
        {
            LinkStyleEnum.Straight => "edgeStyle=none;",
            LinkStyleEnum.Curved => "edgeStyle=orthogonalEdgeStyle;curved=1;curveGeometry=1;",
            _ => "edgeStyle=orthogonalEdgeStyle;"
        };
        var corners = settings.RoundedCorners ? "rounded=1;" : "rounded=0;";
        var jumps = settings.LineJumps == LineJumpsEnum.None
            ? ""
            : $"jumpStyle={settings.LineJumps.ToString().ToLowerInvariant()};jumpSize=10;";
        return string.Create(CultureInfo.InvariantCulture,
            $"{path}{corners}{jumps}endArrow=classic;exitX={GetSide(link.ArrivesOnRight)};exitY={GetHeight(link.Target, link.TargetColumn, link.TargetTitleShare)};"
            + $"entryX={GetSide(link.LeavesFromRight)};entryY={GetHeight(link.Source, link.ReferencingColumn, link.SourceTitleShare)};");
    }

    private static int GetSide(bool isRight) => isRight ? 1 : 0;

    // The place is relative to the row of the column, or to the whole table when the column has no row.
    private static double GetHeight(TableBox box, IColumn? column, double titleShare) =>
        box.HasRow(column) ? 0.5 : Math.Round(box.GetEndHeight(column, titleShare) / box.Height, 4);

    // SQLite accepts any character in a name, but XML does not. An incomplete character becomes "�".
    private static string RemoveInvalidCharacters(string text) =>
        string.Concat(text.EnumerateRunes().Where(rune => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)));
}
