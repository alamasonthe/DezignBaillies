using DezignBaillies.Dtos;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// Shares the width of the page between the tables on the left, the diagram, and the SQL text and the data on the right.
/// The same object serves all the opened databases.
/// </summary>
public class PanelsViewModel
{
    private double _totalWidth = double.PositiveInfinity;
    private PanelViewModel _lastOpened;

    /// <summary>The user finished a change, which can be saved.</summary>
    public event Action? Chosen;

    public PanelsViewModel() => _lastOpened = Tables;

    public PanelViewModel Tables { get; set; } = new() { Name = "TablesPanel", Label = "the list of objects", Width = 264, SmallestWidth = 240 };

    public PanelViewModel Sql { get; set; } = new() { Name = "SqlPanel", Label = "the SQL and data panel", Width = 300, SmallestWidth = 200 };

    /// <summary>The panels always leave this width to the diagram.</summary>
    public double DiagramWidth { get; set; } = 200;

    /// <summary>Width of the page, without the splitters.</summary>
    public double TotalWidth
    {
        get => _totalWidth;
        set
        {
            _totalWidth = value;
            Arrange();
        }
    }

    public IList<PanelPreferenceDto> GetPreferences() =>
        new[] { Tables, Sql }.Select(panel => new PanelPreferenceDto { Name = panel.Name, Width = (int)panel.Width, IsOpen = panel.IsOpen }).ToList();

    public void Take(IList<PanelPreferenceDto> preferences)
    {
        foreach (var panel in new[] { Tables, Sql })
        {
            var preference = preferences.First(item => item.Name == panel.Name);
            panel.Width = Math.Max(preference.Width, panel.SmallestWidth);
            panel.IsOpen = preference.IsOpen;
        }
    }

    public void SetContent(bool hasTables, bool hasSql)
    {
        if (Tables.IsAvailable == hasTables && Sql.IsAvailable == hasSql)
            return;

        Tables.IsAvailable = hasTables;
        Sql.IsAvailable = hasSql;
        Arrange();
    }

    /// <summary>Shows a panel, even when the user had hidden it.</summary>
    public void Open(PanelViewModel panel)
    {
        if (!panel.IsShown)
            Toggle(panel);
    }

    /// <summary>The right panel covers the diagram, or gives its place back. This choice is not saved.</summary>
    public void ToggleSize()
    {
        Sql.IsEnlarged = !Sql.IsEnlarged;
        Arrange();
    }

    public void Toggle(PanelViewModel panel)
    {
        panel.IsOpen = !panel.IsShown;
        if (panel.IsOpen)
            _lastOpened = panel;
        Arrange();
        Chosen?.Invoke();
    }

    /// <summary>The user releases a splitter.</summary>
    public void CompleteResize()
    {
        Arrange();
        Chosen?.Invoke();
    }

    // A window too narrow for both panels shows only the last opened one. The chosen widths come back when the window grows.
    private void Arrange()
    {
        var room = TotalWidth - DiagramWidth;
        var hasTables = Tables.IsAvailable && Tables.IsOpen;
        var hasSql = Sql.IsAvailable && Sql.IsOpen;
        var hasRoomForBoth = Tables.SmallestWidth + Sql.SmallestWidth <= room;
        Tables.IsShown = hasTables && (hasRoomForBoth || !hasSql || _lastOpened == Tables);
        Sql.IsShown = hasSql && (hasRoomForBoth || !Tables.IsShown);

        // A hidden panel must not hide the diagram.
        Sql.IsEnlarged &= Sql.IsShown;

        // The SQL text gives its place first.
        var sqlWidth = Limit(Sql, room - (Tables.IsShown ? Tables.Width : 0));
        var tablesWidth = Limit(Tables, room - sqlWidth);
        Tables.MaxWidth = Math.Max(Tables.SmallestWidth, room - sqlWidth);
        Sql.MaxWidth = Math.Max(Sql.SmallestWidth, room - tablesWidth);

        Tables.NotifyChange();
        Sql.NotifyChange();
    }

    private static double Limit(PanelViewModel panel, double room) =>
        panel.IsShown ? Math.Max(panel.SmallestWidth, Math.Min(panel.Width, room)) : 0;
}
