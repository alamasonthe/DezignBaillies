using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DrawIOMsagl;

/// <summary>Rectangle of a table: a title, then one row per shown column with its key, name and, if shown, type.</summary>
internal class TableBox
{
    // The generator has no screen to measure the text, so its width is estimated.
    private static double CharacterWidth { get; set; } = 7;
    private static double CellMargin { get; set; } = 16;

    private static double FavoriteWidth { get; set; } = 24;
    private static double MinimumTitleHeight { get; set; } = 30;
    private static double LinkEndSpacing { get; set; } = 10;

    internal static double RowHeight { get; set; } = 26;

    internal ITable Table { get; set; }
    internal string Title { get; set; }
    internal double X { get; set; }
    internal double Y { get; set; }
    internal double KeyWidth { get; set; }
    internal double NameWidth { get; set; }
    internal double TypeWidth { get; set; }

    /// <summary>Number of link ends on the title, because their column is not shown. The title grows to keep them apart.</summary>
    internal int TitleEndCount { get; set; }

    internal double TitleHeight => Math.Max(MinimumTitleHeight, (TitleEndCount + 1) * LinkEndSpacing);
    internal double Width => KeyWidth + NameWidth + TypeWidth;
    internal double Height => TitleHeight + Table.Columns.Count * RowHeight;

    internal TableBox(ITable table, string title, IDiagramOptions options)
    {
        Table = table;
        Title = title;
        KeyWidth = GetWidth(table.Columns.Select(GetKeyText));
        NameWidth = GetWidth(table.Columns.Select(column => column.Name));
        TypeWidth = options.ShowTypes ? GetWidth(table.Columns.Select(column => column.DataType)) : 0;

        // The last cell of the rows takes the space of the mark of the favorites and of a long title.
        var markWidth = options.ShowFavorites && table.Columns.Count > 0 ? FavoriteWidth : 0;
        var missingWidth = Math.Max(markWidth, GetWidth([title]) - Width);
        if (options.ShowTypes)
            TypeWidth += missingWidth;
        else
            NameWidth += missingWidth;
    }

    internal string GetKeyText(IColumn column)
    {
        var keys = new List<string>();
        if (Table.PrimaryKey?.Columns.Contains(column) == true)
            keys.Add("PK");
        if (Table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column)))
            keys.Add("FK");

        return string.Join(", ", keys);
    }

    internal bool HasRow(IColumn? column) => column is not null && Table.Columns.Contains(column);

    /// <summary>Returns the height of a link end, from the top of the box: the middle of its row, or its place on the title.</summary>
    /// <param name="titleShare">Place on the title, from 0 at its top to 1 at its bottom. Unused when the column has a row.</param>
    internal double GetEndHeight(IColumn? column, double titleShare) =>
        HasRow(column) ? TitleHeight + (Table.Columns.IndexOf(column!) + 0.5) * RowHeight : TitleHeight * titleShare;

    private static double GetWidth(IEnumerable<string> texts)
    {
        return texts.Select(text => text.Length).DefaultIfEmpty().Max() * CharacterWidth + CellMargin;
    }
}
