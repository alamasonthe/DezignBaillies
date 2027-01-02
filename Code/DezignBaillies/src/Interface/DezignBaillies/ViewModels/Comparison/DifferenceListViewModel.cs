using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>The differences under their headings, with the search, the filters and the selected line.</summary>
public class DifferenceListViewModel : SectionListViewModel<ComparisonRowViewModel>
{
    private ScriptChoicesViewModel _choices;
    private IDatabaseComparison? _result;
    private string? _referenceName;
    private string? _comparedName;
    private int _shownCount;
    private int _hiddenCount;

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
        ClearRows();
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

    private void ShowRowsAfter(string? change)
    {
        if (change == nameof(ComparisonFilterViewModel.IsShown))
            ShowRows();
    }

    /// <summary>Selects a part of the selected object, and shows it in the list.</summary>
    public void OpenPart(ComparisonRowViewModel part)
    {
        if (SelectedRow is { HasParts: true } row)
            ExpandTo(row, part);
    }

    protected override bool CanBeFirstSelected(ComparisonRowViewModel row) => IsSearching ? row.Difference is not null || row.UnreadPart is not null : base.CanBeFirstSelected(row);

    protected override IList<ComparisonRowViewModel> CreateRows()
    {
        var rows = new List<ComparisonRowViewModel>();
        bool IsFound(IDatabaseObjectDifference difference) => this.IsFound($"{DifferenceAdapter.GetOwnerName(difference)} {DifferenceAdapter.GetName(difference)} {DatabaseObjectTypeAdapter.GetName(difference)}");

        var differences = _result?.Differences ?? [];
        var found = differences.Where(IsFound).ToList();
        foreach (var filter in Filters)
            filter.Take(DifferenceAdapter.GetStateText(filter.State, _referenceName, _comparedName),
                DifferenceAdapter.GetShortStateText(filter.State, _referenceName, _comparedName), found.Count(difference => difference.State == filter.State),
                differences.Any(difference => difference.State == filter.State));

        var shown = found.Where(difference => Filters.First(filter => filter.State == difference.State).IsShown).ToList();
        _shownCount = shown.Count;
        _hiddenCount = found.Count - shown.Count;
        var sections = shown.GroupBy(DatabaseObjectTypeAdapter.GetSectionTitle).ToList();

        // What was not read is not a difference: it is always shown, and never counted with them.
        var unreadParts = (_result?.UnreadParts ?? []).Where(part => this.IsFound($"{UnreadPartAdapter.GetName(part)} Structure")).ToList();
        var openSection = GetOpenSection([.. sections.Select(section => section.Key), .. unreadParts.Take(1).Select(_ => UnreadTitle)]);
        foreach (var section in sections)
        {
            var heading = CreateSection(section.Key, openSection, section.Count(), DifferenceAdapter.GetCountText(section.Count()));
            heading.Differences = section.ToList();
            rows.Add(heading);
            if (!heading.IsExpanded)
                continue;

            foreach (var item in section.GroupBy(DifferenceAdapter.GetOwnerName))
            {
                var parts = item.Where(difference => difference.OwnerName is not null).ToList();
                var isExpanded = parts.Count > 0 && IsExpanded(DifferenceAdapter.GetObjectKey(item.First()));
                var row = DifferenceAdapter.CreateObject(item.First(), item.FirstOrDefault(difference => difference.OwnerName is null), parts.Count, isExpanded,
                    _referenceName, _comparedName);
                row.Differences = item.ToList();
                row.Parts = parts.Select(part => DifferenceAdapter.CreatePart(part, _referenceName, _comparedName)).ToList();
                rows.Add(row);
                if (row.IsExpanded)
                    rows.AddRange(row.Parts);
            }
        }
        if (unreadParts.Count > 0)
        {
            var heading = CreateSection(UnreadTitle, openSection, unreadParts.Count, unreadParts.Count == 1 ? "1 part" : $"{unreadParts.Count} parts");
            rows.Add(heading);
            if (heading.IsExpanded)
                rows.AddRange(unreadParts.Select(DifferenceAdapter.CreateUnreadPart));
        }
        foreach (var row in rows.Concat(rows.Where(row => !row.IsExpanded).SelectMany(row => row.Parts)))
        {
            row.ShowChoice(_choices.GetChoice(row));
            row.ChoiceRequested += _choices.Choose;
        }
        return rows;
    }

    private static string UnreadTitle { get; set; } = "Not completely read";

    private ComparisonRowViewModel CreateSection(string title, string? openSection, int count, string countText) =>
        DifferenceAdapter.CreateSection(title, IsSearching ? IsExpanded(title) : title == openSection, count, countText);
}
