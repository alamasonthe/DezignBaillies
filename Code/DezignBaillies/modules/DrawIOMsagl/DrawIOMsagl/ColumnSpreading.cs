namespace DrawIOMsagl;

/// <summary>Spreads the highest columns of a group of tables over several columns, to fill the width of a screen.</summary>
internal class ColumnSpreading(double spacing)
{
    private static double ScreenRatio { get; set; } = 16.0 / 9;

    internal void Spread(IList<TableBox> group)
    {
        var columns = GetColumns(group);
        var bestHeight = GetScreenHeight(group.Max(box => box.X + box.Width), group.Max(box => box.Y + box.Height));
        IList<IList<TableBox>>? best = null;

        // The height grows until no column is cut.
        IList<IList<TableBox>> spread;
        var maximumHeight = group.Max(box => box.Height);
        do
        {
            spread = columns.SelectMany(column => Cut(column, maximumHeight)).ToList();
            var height = GetScreenHeight(spread.Sum(GetWidth) + (spread.Count - 1) * spacing, spread.Max(GetHeight));
            if (height < bestHeight)
            {
                bestHeight = height;
                best = spread;
            }

            maximumHeight *= 1.1;
        }
        while (spread.Count > columns.Count);

        // Without a better choice, the tables stay where they are.
        if (best is not null)
            Place(best);
    }

    /// <summary>Returns the height of the smallest screen that shows this size.</summary>
    private static double GetScreenHeight(double width, double height) => Math.Max(height, width / ScreenRatio);

    // The tables of a column have the same center, except for the rounding of their position.
    private static IList<IList<TableBox>> GetColumns(IList<TableBox> group)
    {
        var columns = new List<IList<TableBox>>();
        foreach (var box in group.OrderBy(GetCenter))
        {
            if (columns.Count == 0 || GetCenter(box) - GetCenter(columns[^1][0]) > 2)
                columns.Add([]);
            columns[^1].Add(box);
        }

        return columns.Select(IList<TableBox> (column) => column.OrderBy(box => box.Y).ToList()).ToList();
    }

    private static double GetCenter(TableBox box) => box.X + box.Width / 2;

    // Neighbors go to different columns, so each table stays at about the same height as before.
    private IEnumerable<IList<TableBox>> Cut(IList<TableBox> column, double maximumHeight)
    {
        var count = Math.Min(column.Count, (int)Math.Ceiling((GetHeight(column) + spacing) / (maximumHeight + spacing)));
        return column.Index().GroupBy(item => item.Index % count, IList<TableBox> (_, items) => items.Select(item => item.Item).ToList());
    }

    private static double GetWidth(IList<TableBox> column) => column.Max(box => box.Width);

    private double GetHeight(IList<TableBox> column) => column.Sum(box => box.Height) + (column.Count - 1) * spacing;

    private void Place(IList<IList<TableBox>> columns)
    {
        var height = columns.Max(GetHeight);
        double left = 0;
        foreach (var column in columns)
        {
            var top = Math.Round((height - GetHeight(column)) / 2);
            foreach (var box in column)
            {
                box.X = left;
                box.Y = top;
                top += box.Height + spacing;
            }

            left += GetWidth(column) + spacing;
        }
    }
}
