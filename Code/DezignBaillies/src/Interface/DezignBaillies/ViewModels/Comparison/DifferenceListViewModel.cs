using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>The differences under their headings, with the search, the filters and the selected line.</summary>
public class DifferenceListViewModel : INotifyPropertyChanged
{
    private ScriptChoicesViewModel _choices;
    private IDatabaseComparison? _result;
    private string? _referenceName;
    private string? _comparedName;
    private ComparisonRowViewModel? _selectedRow;
    private string _search = "";
    private int _shownCount;
    private int _hiddenCount;
    private string? _openSection;
    private IDictionary<string, bool> _expansions = new Dictionary<string, bool>();
    private IDictionary<string, bool> _searchExpansions = new Dictionary<string, bool>();

    /// <summary>An empty name means all the properties, the selected line included.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    public DifferenceListViewModel(ScriptChoicesViewModel choices)
    {
        _choices = choices;
        _choices.Changed += ShowRowChoices;
        foreach (var filter in Filters)
            filter.PropertyChanged += (_, change) => ShowRowsAfter(change.PropertyName);
    }

    /// <summary>Empties the list while two databases are being compared.</summary>
    public void Clear()
    {
        _result = null;
        _selectedRow = null;
        TakeRows([]);
        NotifyChange();
    }

    /// <param name="result">Null when the databases could not be compared.</param>
    public void Show(IDatabaseComparison? result, string referenceName, string comparedName)
    {
        (_result, _referenceName, _comparedName) = (result, referenceName, comparedName);
        ShowRows();
    }

    // A choice also changes the lines above and below it.
    private void ShowRowChoices()
    {
        foreach (var row in Rows.Concat(Rows.SelectMany(row => row.Parts)))
            row.ShowChoice(_choices.GetChoice(row));
    }

    /// <summary>There is something to list, even when the search or the choices hide it.</summary>
    public bool HasResult => _result is not null && _result.Differences.Count + _result.UnreadParts.Count > 0;

    /// <summary>Heading of the list: the number of its differences, among all of them when some are hidden.</summary>
    public string Summary
    {
        get
        {
            if (!HasResult)
                return "";

            var total = _result!.Differences.Count;
            return _shownCount == total ? DifferenceAdapter.GetCountText(total) : $"{_shownCount} of {DifferenceAdapter.GetCountText(total)}";
        }
    }

    /// <summary>The choices never hide something without telling it. What the search does not find is not counted here.</summary>
    public string FilterText => _hiddenCount == 0 ? "Filter" : $"Filter ({_hiddenCount} hidden)";

    public IList<ComparisonFilterViewModel> Filters { get; set; } =
    [
        new() { State = DifferenceEnum.OnlyInReference },
        new() { State = DifferenceEnum.OnlyInCompared },
        new() { State = DifferenceEnum.Different },
        new() { State = DifferenceEnum.NotComparable }
    ];

    /// <summary>The differences that match the search and the filters, under their headings.</summary>
    public IList<ComparisonRowViewModel> Rows { get; set; } = [];

    /// <summary>The headings that stay visible above the rows of the open section, its own heading included. Empty during a search.</summary>
    public IList<ComparisonRowViewModel> HeadingsAbove { get; set; } = [];

    /// <summary>The rows of the open section. A search shows everything here, with the headings.</summary>
    public IList<ComparisonRowViewModel> OpenRows { get; set; } = [];

    /// <summary>The headings that stay visible below the rows of the open section.</summary>
    public IList<ComparisonRowViewModel> HeadingsBelow { get; set; } = [];

    private void TakeRows(IList<ComparisonRowViewModel> rows)
    {
        Rows = rows;
        var above = IsSearching ? 0 : rows.TakeWhile(row => row.Level == 0).Count();
        var below = IsSearching ? 0 : rows.Skip(above).SkipWhile(row => row.Level > 0).Count();
        HeadingsAbove = rows.Take(above).ToList();
        OpenRows = rows.Skip(above).Take(rows.Count - above - below).ToList();
        HeadingsBelow = rows.Skip(rows.Count - below).ToList();
    }

    public string Search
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

    public ComparisonRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            _selectedRow = value;
            NotifyChange();
        }
    }

    private void ShowRowsAfter(string? change)
    {
        if (change == nameof(ComparisonFilterViewModel.IsShown))
            ShowRows();
    }

    private bool IsSearching => !string.IsNullOrWhiteSpace(_search);

    // A search opens its own lines, so the list is the same again after it.
    private IDictionary<string, bool> Expansions => IsSearching ? _searchExpansions : _expansions;

    // At first, the objects hide their parts. A search shows everything.
    private bool IsExpanded(string key) => Expansions.TryGetValue(key, out var isExpanded) ? isExpanded : IsSearching;

    // One section is open at a time: at first, or when the open one has nothing more to show, it is the first one. An empty name means that the user closed it.
    private string? GetOpenSection(IList<string> names) =>
        _openSection is not null && (_openSection.Length == 0 || names.Contains(_openSection)) ? _openSection : names.FirstOrDefault();

    /// <summary>Shows or hides what is below a section or an object.</summary>
    public void Expand(ComparisonRowViewModel row, bool isExpanded)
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

    /// <summary>Selects a part of the selected object, and shows it in the list.</summary>
    public void OpenPart(ComparisonRowViewModel part)
    {
        if (_selectedRow is not { HasParts: true } row)
            return;

        Expansions[row.Key] = true;
        _selectedRow = part;
        ShowRows();
    }

    private void ShowRows()
    {
        var key = _selectedRow?.Key;
        TakeRows(CreateRows());
        NotifyChange(nameof(Rows));

        _selectedRow = Rows.FirstOrDefault(row => row.Key == key)
            ?? Rows.FirstOrDefault(row => IsSearching ? row.Difference is not null : row.Level == 1) ?? Rows.FirstOrDefault();
        NotifyChange();
    }

    private IList<ComparisonRowViewModel> CreateRows()
    {
        var rows = new List<ComparisonRowViewModel>();
        var words = _search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool IsFound(IDifference difference) =>
            words.All(word => $"{DifferenceAdapter.GetOwnerName(difference)} {difference.Name} {difference.Kind}".Contains(word, StringComparison.OrdinalIgnoreCase));

        var differences = _result?.Differences ?? [];
        var found = differences.Where(IsFound).ToList();
        foreach (var filter in Filters)
            filter.Take(DifferenceAdapter.GetStateText(filter.State, _referenceName, _comparedName),
                DifferenceAdapter.GetShortStateText(filter.State, _referenceName, _comparedName), found.Count(difference => difference.State == filter.State),
                differences.Any(difference => difference.State == filter.State));

        // What was not read is not a difference: it is always shown, and never counted with them.
        var shown = found.Where(difference => Filters.First(filter => filter.State == difference.State).IsShown).ToList();
        _shownCount = shown.Count;
        _hiddenCount = found.Count - shown.Count;
        var sections = shown.Concat(_result?.UnreadParts.Where(IsFound) ?? []).GroupBy(GetSectionName).ToList();
        var openSection = GetOpenSection(sections.Select(section => section.Key).ToList());
        foreach (var section in sections)
        {
            var isUnread = _result!.UnreadParts.Contains(section.First());
            var count = section.Count();
            var heading = DifferenceAdapter.CreateSection(section.Key, IsSearching ? IsExpanded(section.Key) : section.Key == openSection, count, !isUnread ? DifferenceAdapter.GetCountText(count) : count == 1 ? "1 part" : $"{count} parts");
            heading.Differences = isUnread ? [] : section.ToList();
            rows.Add(heading);
            if (!heading.IsExpanded)
                continue;

            foreach (var item in section.GroupBy(DifferenceAdapter.GetOwnerName))
            {
                var parts = item.Where(difference => difference.OwnerName is not null).ToList();
                var isExpanded = parts.Count > 0 && IsExpanded(DifferenceAdapter.GetObjectKey(item.First()));
                var row = DifferenceAdapter.CreateObject(item.First(), item.FirstOrDefault(difference => difference.OwnerName is null), parts.Count, isExpanded,
                    _referenceName, _comparedName);
                row.Differences = isUnread ? [] : item.ToList();
                row.Parts = parts.Select(part => DifferenceAdapter.CreatePart(part, _referenceName, _comparedName)).ToList();
                rows.Add(row);
                if (row.IsExpanded)
                    rows.AddRange(row.Parts);
            }
        }
        foreach (var row in rows.Concat(rows.Where(row => !row.IsExpanded).SelectMany(row => row.Parts)))
        {
            row.ShowChoice(_choices.GetChoice(row));
            row.ChoiceRequested += _choices.Choose;
        }
        return rows;
    }

    private string GetSectionName(IDifference difference) =>
        _result!.UnreadParts.Contains(difference) ? "Not completely read" : difference.GroupName;

    // An empty name means all the properties.
    private void NotifyChange(string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
