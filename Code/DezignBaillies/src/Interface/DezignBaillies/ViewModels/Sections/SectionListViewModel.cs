using System.Collections;
using System.ComponentModel;

namespace DezignBaillies.ViewModels.Sections;

/// <summary>A list with sections: one is open at a time, and a search opens all of them. The open section and the opened lines are the same again after the search.</summary>
public abstract class SectionListViewModel<TRow> : ISectionListViewModel where TRow : class, ISectionRowViewModel
{
    private TRow? _selectedRow;
    private string _search = "";
    private string? _openSection;
    private IDictionary<string, bool> _expansions = new Dictionary<string, bool>();
    private IDictionary<string, bool> _searchExpansions = new Dictionary<string, bool>();

    /// <summary>An empty name means all the properties, the selected line included.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>All the lines that are not hidden, headings included.</summary>
    public IList<TRow> Rows { get; set; } = [];

    /// <summary>The headings that stay visible above the rows of the open section, its own heading included. Empty during a search.</summary>
    public IList<TRow> HeadingsAbove { get; set; } = [];

    /// <summary>The rows of the open section. A search shows everything here, with the headings.</summary>
    public IList<TRow> OpenRows { get; set; } = [];

    /// <summary>The headings that stay visible below the rows of the open section.</summary>
    public IList<TRow> HeadingsBelow { get; set; } = [];

    public virtual string Search
    {
        get => _search;
        set
        {
            _search = value;

            // Every new search shows all that it finds.
            _searchExpansions.Clear();
            ShowRows();
        }
    }

    public TRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            _selectedRow = value;
            NotifyChange();
        }
    }

    protected bool IsSearching => !string.IsNullOrWhiteSpace(_search);

    /// <summary>Every word of the search must be in the text.</summary>
    protected bool IsFound(string text) =>
        _search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    // A search opens its own lines, so the list is the same again after it.
    private IDictionary<string, bool> Expansions => IsSearching ? _searchExpansions : _expansions;

    /// <summary>At first, the objects hide their parts. A search shows everything.</summary>
    protected bool IsExpanded(string key) => Expansions.TryGetValue(key, out var isExpanded) ? isExpanded : IsSearching;

    /// <summary>One section is open at a time: at first, or when the open one has nothing more to show, it is the first one. An empty name means that the user closed it.</summary>
    protected string? GetOpenSection(IList<string> names) =>
        _openSection is not null && (_openSection.Length == 0 || names.Contains(_openSection)) ? _openSection : names.FirstOrDefault();

    /// <summary>Shows or hides what is below a section or an object.</summary>
    public void Expand(TRow row, bool isExpanded)
    {
        if (!row.HasParts || row.IsExpanded == isExpanded)
            return;

        // The first line of the section that opens is selected.
        _selectedRow = row;
        if (row.Level == 0 && !IsSearching)
        {
            _openSection = isExpanded ? row.Key : "";
            if (isExpanded)
                _selectedRow = null;
        }
        else
        {
            Expansions[row.Key] = isExpanded;
        }
        ShowRows();
    }

    /// <summary>Shows what is below a line, and selects one of its parts.</summary>
    protected void ExpandTo(TRow row, TRow part)
    {
        Expansions[row.Key] = true;
        _selectedRow = part;
        ShowRows();
    }

    protected void ClearRows()
    {
        _selectedRow = null;
        TakeRows([]);
        NotifyChange();
    }

    /// <summary>Writes the lines again. The selected one stays when it still exists.</summary>
    protected void ShowRows()
    {
        var key = _selectedRow?.Key;
        TakeRows(CreateRows());
        NotifyChange(nameof(Rows));

        _selectedRow = Rows.FirstOrDefault(row => row.Key == key) ?? Rows.FirstOrDefault(CanBeFirstSelected) ?? Rows.FirstOrDefault();
        NotifyChange();
    }

    protected abstract IList<TRow> CreateRows();

    protected virtual bool CanBeFirstSelected(TRow row) => row.Level == 1;

    private void TakeRows(IList<TRow> rows)
    {
        Rows = rows;
        var above = IsSearching ? 0 : rows.TakeWhile(row => row.Level == 0).Count();
        var below = IsSearching ? 0 : rows.Skip(above).SkipWhile(row => row.Level > 0).Count();
        HeadingsAbove = rows.Take(above).ToList();
        OpenRows = rows.Skip(above).Take(rows.Count - above - below).ToList();
        HeadingsBelow = rows.Skip(rows.Count - below).ToList();
    }

    protected void NotifyChange(string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    #region The same list for the screen

    IList ISectionListViewModel.Rows { get => (IList)Rows; set => Rows = (IList<TRow>)value; }

    IList ISectionListViewModel.HeadingsAbove { get => (IList)HeadingsAbove; set => HeadingsAbove = (IList<TRow>)value; }

    IList ISectionListViewModel.OpenRows { get => (IList)OpenRows; set => OpenRows = (IList<TRow>)value; }

    IList ISectionListViewModel.HeadingsBelow { get => (IList)HeadingsBelow; set => HeadingsBelow = (IList<TRow>)value; }

    ISectionRowViewModel? ISectionListViewModel.SelectedRow { get => SelectedRow; set => SelectedRow = (TRow?)value; }

    void ISectionListViewModel.Expand(ISectionRowViewModel row, bool isExpanded) => Expand((TRow)row, isExpanded);

    #endregion
}
