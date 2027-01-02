namespace DrawIOMsagl;

/// <summary>
/// Keeps apart the links that end on the title of a table, because their column is not shown.
/// The links that start from the same table share one place, as they share the row of its key.
/// </summary>
internal static class TitleEnds
{
    /// <summary>Makes the titles high enough. The tables are not placed yet, so all the ends may be on the same side.</summary>
    internal static void Reserve(IList<TableLink> links)
    {
        foreach (var ends in GetEnds(links).GroupBy(end => end.Box))
            ends.Key.TitleEndCount = ends.Count();
    }

    /// <summary>Spreads the ends of each side, in the order of the tables at the other end to avoid crossings.</summary>
    internal static void Spread(IList<TableLink> links)
    {
        foreach (var side in GetEnds(links).GroupBy(end => (end.Box, end.IsRight)))
        {
            var ends = side.OrderBy(end => end.OtherCenter).ToList();
            foreach (var (index, end) in ends.Index())
                end.Place((index + 1.0) / (ends.Count + 1));
        }
    }

    private static IEnumerable<(TableBox Box, bool IsRight, double OtherCenter, Action<double> Place)> GetEnds(IList<TableLink> links)
    {
        foreach (var link in links.Where(link => !link.Source.HasRow(link.ReferencingColumn)))
            yield return (link.Source, link.LeavesFromRight, GetCenter(link.Target), share => link.SourceTitleShare = share);

        foreach (var group in links.Where(link => !link.Target.HasRow(link.TargetColumn)).GroupBy(link => (link.Target, link.ArrivesOnRight)))
        {
            yield return (group.Key.Target, group.Key.ArrivesOnRight, group.Average(link => GetCenter(link.Source)), share =>
            {
                foreach (var link in group)
                    link.TargetTitleShare = share;
            });
        }
    }

    private static double GetCenter(TableBox box) => box.Y + box.Height / 2;
}
