using DezignBaillies.Contracts.Databases;

namespace DrawIOMsagl;

/// <summary>Rectangle of a table: a title, then one row per column with its key, name and type.</summary>
internal class TableBox
{
    // The generator has no screen to measure the text, so its width is estimated.
    private static double CharacterWidth { get; set; } = 7;
    private static double CellMargin { get; set; } = 16;

    internal static double TitleHeight { get; set; } = 30;
    internal static double RowHeight { get; set; } = 26;

    internal ITable Table { get; set; }
    internal string Title { get; set; }
    internal double X { get; set; }
    internal double Y { get; set; }
    internal double KeyWidth { get; set; }
    internal double NameWidth { get; set; }
    internal double TypeWidth { get; set; }

    internal double Width => KeyWidth + NameWidth + TypeWidth;
    internal double Height => TitleHeight + Table.Columns.Count * RowHeight;

    internal TableBox(ITable table, string title)
    {
        Table = table;
        Title = title;
        KeyWidth = GetWidth(table.Columns.Select(GetKeyText));
        NameWidth = GetWidth(table.Columns.Select(column => column.Name));
        TypeWidth = Math.Max(GetWidth(table.Columns.Select(column => column.DataType)),
            GetWidth([title]) - KeyWidth - NameWidth);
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

    /// <summary>Returns the middle of a row, from the top of the box. The title replaces an unknown column.</summary>
    internal double GetRowCenter(IColumn? column)
    {
        var index = column is null ? -1 : Table.Columns.IndexOf(column);
        return index < 0 ? TitleHeight / 2 : TitleHeight + (index + 0.5) * RowHeight;
    }

    private static double GetWidth(IEnumerable<string> texts)
    {
        return texts.Select(text => text.Length).DefaultIfEmpty().Max() * CharacterWidth + CellMargin;
    }
}
