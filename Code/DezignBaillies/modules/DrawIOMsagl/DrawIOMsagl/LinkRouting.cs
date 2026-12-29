using Microsoft.Msagl.Core.Geometry;
using Microsoft.Msagl.Core.Geometry.Curves;
using Microsoft.Msagl.Core.Layout;
using Microsoft.Msagl.Routing.Rectilinear;

namespace DrawIOMsagl;

/// <summary>Finds a path with right angles for each link, around the tables.</summary>
internal class LinkRouting(double spacing)
{
    internal void Route(IList<TableBox> boxes, IList<TableLink> links)
    {
        var graph = new GeometryGraph();
        var nodes = new Dictionary<TableBox, Node>();
        foreach (var box in boxes)
        {
            // The vertical axis goes up in MSAGL and down in draw.io.
            var center = new Point(box.X + box.Width / 2, -(box.Y + box.Height / 2));
            nodes[box] = new Node(CurveFactory.CreateRectangle(box.Width, box.Height, center));
            graph.Nodes.Add(nodes[box]);
        }

        foreach (var link in links)
            ChooseSides(link);
        TitleEnds.Spread(links);

        var edges = new Dictionary<TableLink, Edge>();
        foreach (var link in links)
        {
            if (link.Source == link.Target)
                RouteBesideTable(link);
            else
                edges[link] = CreateEdge(link, nodes);
        }

        foreach (var edge in edges.Values)
            graph.Edges.Add(edge);
        if (edges.Count > 0)
            new RectilinearEdgeRouter(graph, padding: spacing / 8, cornerFitRadius: 0, useSparseVisibilityGraph: true, spacing / 8).Run();

        foreach (var (link, edge) in edges)
            link.Bends = GetBends(link, edge.Curve);
    }

    private static void ChooseSides(TableLink link)
    {
        // Two tables one above the other are linked by the same side.
        link.LeavesFromRight = link.Target.X + link.Target.Width > link.Source.X;
        link.ArrivesOnRight = link.Target.X < link.Source.X + link.Source.Width;
    }

    private void RouteBesideTable(TableLink link)
    {
        var x = link.Source.X + link.Source.Width + spacing / 4;
        link.Bends = [(x, link.SourceY), (x, link.TargetY)];
    }

    private static Edge CreateEdge(TableLink link, IDictionary<TableBox, Node> nodes)
    {
        var source = nodes[link.Source];
        var target = nodes[link.Target];
        return new Edge(source, target)
        {
            SourcePort = new FloatingPort(source.BoundaryCurve,
                GetPort(link.Source, link.SourceY, link.LeavesFromRight)),
            TargetPort = new FloatingPort(target.BoundaryCurve,
                GetPort(link.Target, link.TargetY, link.ArrivesOnRight))
        };
    }

    private static Point GetPort(TableBox box, double y, bool isRight)
    {
        return new Point(isRight ? box.X + box.Width : box.X, -y);
    }

    private static IList<(double X, double Y)> GetBends(TableLink link, ICurve curve)
    {
        var segments = curve is Curve path ? path.Segments : [curve];
        var bends = segments.Skip(1)
            .Select(segment => (X: Math.Round(segment.Start.X, 1), Y: Math.Round(-segment.Start.Y, 1)))
            .ToList();

        // MSAGL moves the ends to separate the links, but they must stay in front of their column.
        if (bends.Count > 1)
        {
            bends[0] = (bends[0].X, link.SourceY);
            bends[^1] = (bends[^1].X, link.TargetY);
        }

        return bends;
    }
}
