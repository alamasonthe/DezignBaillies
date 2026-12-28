using DezignBaillies.Contracts.Contributions;
using Microsoft.Msagl.Core.Geometry;
using Microsoft.Msagl.Core.Geometry.Curves;
using Microsoft.Msagl.Core.Layout;
using Microsoft.Msagl.Layout.Layered;

namespace DrawIOMsagl;

/// <summary>
/// Places each group of linked tables with MSAGL, from left to right, then puts the groups side by side.
/// The tables without link come last.
/// </summary>
internal class TablePlacement(double spacing, DiagramLayoutEnum layout)
{
    internal void Place(IList<TableBox> boxes, IList<TableLink> links)
    {
        var groups = GetGroups(boxes, links);
        var linked = groups.Where(group => group.Count > 1).ToList();
        foreach (var group in linked)
        {
            PlaceGroup(group, links);
            if (layout == DiagramLayoutEnum.Horizontal)
                new ColumnSpreading(spacing).Spread(group);
        }

        var maximumWidth = GetMaximumWidth(groups);
        var bottom = PlaceInRows(linked, 0, maximumWidth);
        PlaceInRows(groups.Where(group => group.Count == 1).OrderBy(group => group[0].Height).ToList(), bottom, maximumWidth);
    }

    // The diagram is a little wider than high, but never narrower than its widest group.
    private double GetMaximumWidth(IList<IList<TableBox>> groups)
    {
        var sizes = groups.Select(GetSize).ToList();
        var area = sizes.Sum(size => size.Width * size.Height);
        return Math.Max(Math.Sqrt(area * 1.6), sizes.Select(size => size.Width).DefaultIfEmpty().Max());
    }

    // The size includes the space before the next group.
    private (double Width, double Height) GetSize(IList<TableBox> group)
    {
        return (group.Max(box => box.X + box.Width) + spacing, group.Max(box => box.Y + box.Height) + spacing);
    }

    private static IList<IList<TableBox>> GetGroups(IList<TableBox> boxes, IList<TableLink> links)
    {
        var neighbors = links
            .SelectMany(link => new[] { (From: link.Source, To: link.Target), (From: link.Target, To: link.Source) })
            .ToLookup(pair => pair.From, pair => pair.To);
        var groups = new List<IList<TableBox>>();
        var visited = new HashSet<TableBox>();

        foreach (var box in boxes.Where(visited.Add))
        {
            var group = new List<TableBox> { box };
            for (var index = 0; index < group.Count; index++)
                group.AddRange(neighbors[group[index]].Where(visited.Add));
            groups.Add(group);
        }

        return groups;
    }

    private void PlaceGroup(IList<TableBox> group, IList<TableLink> links)
    {
        var graph = new GeometryGraph();
        var nodes = new Dictionary<TableBox, Node>();
        foreach (var box in group)
        {
            nodes[box] = new Node(CurveFactory.CreateRectangle(box.Width, box.Height, new Point()));
            graph.Nodes.Add(nodes[box]);
        }

        // Several links between two tables count once, and a link to the same table changes nothing.
        var pairs = links
            .Where(link => link.Source != link.Target && nodes.ContainsKey(link.Source))
            .Select(link => (link.Target, link.Source))
            .Distinct();
        foreach (var (target, source) in pairs)
            graph.Edges.Add(new Edge(nodes[target], nodes[source]));

        // MSAGL works from top to bottom. The rotation gives an order from left to right.
        var settings = new SugiyamaLayoutSettings
        {
            NodeSeparation = spacing,
            LayerSeparation = spacing,
            Transformation = PlaneTransformation.Rotation(Math.PI / 2)
        };
        new LayeredLayout(graph, settings).Run();

        // The vertical axis goes up in MSAGL and down in draw.io.
        foreach (var (box, node) in nodes)
        {
            box.X = Math.Round(node.BoundingBox.Left - graph.Nodes.Min(item => item.BoundingBox.Left));
            box.Y = Math.Round(graph.Nodes.Max(item => item.BoundingBox.Top) - node.BoundingBox.Top);
        }
    }

    /// <summary>Puts the groups side by side, in as many rows as needed.</summary>
    /// <returns>The vertical position below the last row.</returns>
    private double PlaceInRows(IList<IList<TableBox>> groups, double top, double maximumWidth)
    {
        double left = 0;
        double rowHeight = 0;

        foreach (var group in groups)
        {
            var (width, height) = GetSize(group);
            if (left > 0 && left + width > maximumWidth)
            {
                top += rowHeight;
                left = 0;
                rowHeight = 0;
            }

            foreach (var box in group)
            {
                box.X += left;
                box.Y += top;
            }

            left += width;
            rowHeight = Math.Max(rowHeight, height);
        }

        return top + rowHeight;
    }
}
