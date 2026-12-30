using System.ComponentModel;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>
/// Two saved databases chosen by the user, and what is not the same in them. Every text goes from the reference to the compared database.
/// </summary>
public sealed class ComparisonViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabaseComparisonService _comparisons;
    private DatabasesService _databases;
    private AnalysisService _analysis;
    private ISqlSyntaxService _syntaxes;
    private IMigrationService _migrations;
    private DatabaseItemViewModel? _reference;
    private DatabaseItemViewModel? _compared;
    private IDatabaseComparison? _result;
    private ComparisonRowViewModel? _selectedRow;
    private string _search = "";
    private string? _error;
    private ISet<int?> _acceptedAnalyses = new HashSet<int?>();
    private bool _isComparing;
    private bool _isAnalyzing;
    private bool _isClosed;
    private int _lastRequest;
    private int _shownCount;
    private int _hiddenCount;
    private IDictionary<string, bool> _choices = new Dictionary<string, bool>();
    private IDictionary<string, bool> _searchChoices = new Dictionary<string, bool>();

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<string>? StatusChanged;

    public ComparisonViewModel(IDatabaseComparisonService comparisons, DatabasesService databases, AnalysisService analysis, ISqlSyntaxService syntaxes,
        IMigrationService migrations, MigrationScriptViewModel script)
    {
        _comparisons = comparisons;
        _databases = databases;
        _analysis = analysis;
        _syntaxes = syntaxes;
        _migrations = migrations;
        Script = script;
        Script.PropertyChanged += (_, _) => ShowChoices();
        _analysis.Started += ShowStart;
        _analysis.Completed += FollowAnalysis;
        foreach (var filter in Filters)
            filter.PropertyChanged += (_, change) => ShowRowsAfter(change.PropertyName);
    }

    #region Databases

    public IList<DatabaseItemViewModel> References { get; set; } = [];

    /// <summary>The other databases of the same type as the reference.</summary>
    public IList<DatabaseItemViewModel> ComparableDatabases { get; set; } = [];

    public DatabaseItemViewModel? Reference
    {
        get => _reference;
        set
        {
            if (value == _reference)
                return;

            // The control forgets its selection when its list is replaced. The new one comes just after.
            _reference = value;
            if (value is null)
                return;

            _notChosen.Clear();
            ChooseCompared(_compared?.Database.Id);
            _ = CompareAsync();
        }
    }

    public DatabaseItemViewModel? Compared
    {
        get => _compared;
        set
        {
            if (value == _compared)
                return;

            _compared = value;
            _notChosen.Clear();
            if (value is not null)
                _ = CompareAsync();
        }
    }

    /// <summary>Reads the list of the databases again and keeps the choices that still exist.</summary>
    /// <param name="openedId">The database to propose as the reference, or null.</param>
    public async Task RefreshAsync(int? openedId = null)
    {
        var (databases, error) = await _databases.TryGetDatabasesAsync();
        if (_isClosed)
            return;

        foreach (var item in databases)
            item.TakeAnalysis(_analysis);
        _error = error;
        var (referenceId, comparedId) = (_reference?.Database.Id ?? openedId, _compared?.Database.Id);
        References = databases;
        NotifyChange(nameof(References));
        _reference = databases.FirstOrDefault(item => item.Database.Id == referenceId);
        ChooseCompared(comparedId);
        await CompareAsync();
    }

    // With only one possible database, there is nothing to choose.
    private void ChooseCompared(int? id)
    {
        ComparableDatabases = _reference is null ? [] : References.Where(item => _comparisons.CanCompare(_reference.Database, item.Database)).ToList();
        NotifyChange(nameof(ComparableDatabases));
        _compared = ComparableDatabases.FirstOrDefault(item => item.Database.Id == id) ?? (ComparableDatabases.Count == 1 ? ComparableDatabases[0] : null);
    }

    public bool CanSwap => _reference is not null && _compared is not null;

    public Task SwapAsync()
    {
        if (!CanSwap)
            return Task.CompletedTask;

        _notChosen.Clear();
        var previous = _reference!.Database.Id;
        _reference = _compared;
        ChooseCompared(previous);
        return CompareAsync();
    }

    #endregion

    #region Analysis

    public bool CanAnalyze => CanSwap && !IsAnalyzing;

    private bool IsAnalyzing => _isAnalyzing || (_reference is not null && _analysis.IsRunning(_reference.Database)) || (_compared is not null && _analysis.IsRunning(_compared.Database));

    /// <summary>Reads one of the two databases again.</summary>
    public Task AnalyzeAsync(DatabaseItemViewModel item) => _analysis.AnalyzeAsync(item.Database);

    /// <summary>Reads the two databases again.</summary>
    public async Task AnalyzeAsync()
    {
        if (!CanAnalyze)
            return;

        _isAnalyzing = true;
        NotifyChange();
        await Task.WhenAll(_analysis.AnalyzeAsync(_reference!.Database), _analysis.AnalyzeAsync(_compared!.Database));
        _isAnalyzing = false;
        await RefreshAsync();
    }

    // The analysis may start from the list of the databases.
    private void ShowStart(IDatabase database)
    {
        foreach (var item in References)
            item.TakeAnalysis(_analysis);
        NotifyChange();
    }

    private async void FollowAnalysis(IDatabase database, string? error)
    {
        if (database.Id != _reference?.Database.Id && database.Id != _compared?.Database.Id)
            return;

        // Both analyses give only one comparison.
        if (!_isAnalyzing)
            await RefreshAsync();
    }

    /// <summary>Tells which analyses are too old to contain everything, or an empty text. They are compared all the same.</summary>
    public string OldAnalysisText
    {
        get
        {
            var old = new[] { (Item: _reference, IsOld: _result?.IsReferenceOutdated == true), (Item: _compared, IsOld: _result?.IsComparedOutdated == true) }
                .Where(side => side.IsOld && side.Item is not null && !_acceptedAnalyses.Contains(side.Item.Database.Id)).Select(side => $"\"{side.Item!.Name}\"").ToList();
            return old.Count == 0 ? ""
                : $"{string.Join(" and ", old)} {(old.Count == 1 ? "was" : "were")} analyzed by an older version of the application, so some differences may be missing.";
        }
    }

    public bool HasOldAnalysis => OldAnalysisText.Length > 0;

    /// <summary>The user knows it. The message does not come back for these two databases while the page is open.</summary>
    public void AcceptOldAnalyses()
    {
        _acceptedAnalyses.Add(_reference?.Database.Id);
        _acceptedAnalyses.Add(_compared?.Database.Id);
        NotifyChange();
    }

    #endregion

    #region Comparison

    /// <summary>There is something to list, even when the search or the choices hide it.</summary>
    public bool HasResult => _result is not null && _result.Differences.Count + _result.UnreadParts.Count > 0;

    /// <summary>What to do, or why there is nothing to show. Empty with a list of differences.</summary>
    public string Message
    {
        get
        {
            if (_error is not null)
                return _error;
            if (References.Count < 2)
                return "Two saved databases are needed. Add a connection to the second one from the home page.";
            if (_reference is null)
                return "Choose the reference, for example the development database. Then choose the database to compare with it.";
            if (ComparableDatabases.Count == 0)
                return $"No other saved database has the same type as \"{_reference.Name}\". Two databases of different types cannot be compared.";
            if (_compared is null)
                return $"Choose the database to compare with \"{_reference.Name}\".";
            if (new[] { _reference, _compared }.Where(item => !item.IsAnalyzed).Select(item => $"\"{item.Name}\"").ToList() is { Count: > 0 } missing)
                return $"{string.Join(" and ", missing)} {(missing.Count == 1 ? "was" : "were")} never analyzed. Select Analyze next to {(missing.Count == 1 ? "it" : "each of them")}.";
            if (_isComparing)
                return "Comparing...";
            if (_result is null)
                return "";
            if (_result.Differences.Count == 0 && _result.UnreadParts.Count == 0)
                return $"No difference. \"{_reference.Name}\" and \"{_compared.Name}\" have the same structure.";
            return Rows.Count == 0 ? "No differences match your search and your choices." : "";
        }
    }

    /// <summary>Heading of the list: the number of its differences, among all of them when some are hidden.</summary>
    public string Summary
    {
        get
        {
            if (!HasResult)
                return "";

            var total = _result!.Differences.Count;
            return _shownCount == total ? GetCountText(total) : $"{_shownCount} of {GetCountText(total)}";
        }
    }

    /// <summary>Tells that the comparison is not complete, or an empty text.</summary>
    public string Notice => _result?.UnreadParts.Count > 0 && !HasOldAnalysis ? "Some parts could not be compared: see the end of the list." : "";

    private string CountText => _result!.Differences.Count switch
    {
        0 => _result.UnreadParts.Count == 0 ? "No difference." : "No difference in what could be read.",
        1 => "1 difference in total.",
        var count => $"{count} differences in total."
    };

    private async Task CompareAsync()
    {
        var request = ++_lastRequest;
        _result = null;
        _selectedRow = null;
        Rows = [];
        _isComparing = _reference is { IsAnalyzed: true } && _compared is { IsAnalyzed: true };
        NotifyChange();
        if (!_isComparing)
        {
            await FollowScriptAsync();
            return;
        }

        var (reference, compared) = (_reference!, _compared!);
        IDatabaseComparison? result = null;
        string? error = null;
        try
        {
            // SQLite reads synchronously, and a large structure takes time.
            result = await Task.Run(() => _comparisons.CompareAsync(reference.Database, compared.Database));
        }
        catch (Exception exception)
        {
            error = $"The databases could not be compared: {exception.Message}";
        }

        // The user may have made another choice in the meantime.
        if (request != _lastRequest || _isClosed)
            return;

        _isComparing = false;
        _error = error;
        _result = result;
        SqlSyntax = _syntaxes.GetSyntax(reference.Database);
        ShowRows();
        if (result is not null)
            StatusChanged?.Invoke($"\"{reference.Name}\" compared with \"{compared.Name}\". {CountText}");
        await FollowScriptAsync();
    }

    private string GetStateText(DifferenceEnum state) => GetStateText(state, _reference?.Name, _compared?.Name);

    private string GetShortStateText(DifferenceEnum state) => GetStateText(state, Shorten(_reference?.Name), Shorten(_compared?.Name));

    private static string GetStateText(DifferenceEnum state, string? reference, string? compared) => state switch
    {
        DifferenceEnum.OnlyInReference => $"Only in {reference}",
        DifferenceEnum.OnlyInCompared => $"Only in {compared}",
        DifferenceEnum.Different => "Different",
        _ => "Cannot be compared"
    };

    // Similar databases often differ only by the end of their names, so the middle is removed.
    private static string? Shorten(string? name) => name is { Length: > 24 } ? $"{name[..10]}…{name[^13..]}" : name;

    #endregion

    #region List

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

    public string Search
    {
        get => _search;
        set
        {
            _search = value;

            // Every new search shows all that it finds.
            _searchChoices.Clear();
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

    // A search has its own choices, so the list is the same again after it.
    private IDictionary<string, bool> Choices => IsSearching ? _searchChoices : _choices;

    // At first, the sections show their objects, and the objects hide their parts. A search shows everything.
    private bool IsExpanded(string key, int level) => Choices.TryGetValue(key, out var isExpanded) ? isExpanded : level == 0 || IsSearching;

    /// <summary>Shows or hides what is below a section or an object.</summary>
    public void Expand(ComparisonRowViewModel row, bool isExpanded)
    {
        if (!row.HasParts || row.IsExpanded == isExpanded)
            return;

        Choices[row.Key] = isExpanded;
        _selectedRow = row;
        ShowRows();
    }

    /// <summary>Selects a part of the selected object, and shows it in the list.</summary>
    public void OpenPart(ComparisonRowViewModel part)
    {
        if (_selectedRow is not { HasParts: true } row)
            return;

        Choices[row.Key] = true;
        _selectedRow = part;
        ShowRows();
    }

    private void ShowRows()
    {
        var key = _selectedRow?.Key;
        Rows = CreateRows();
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
            words.All(word => $"{GetOwnerName(difference)} {difference.Name} {difference.Kind}".Contains(word, StringComparison.OrdinalIgnoreCase));

        var differences = _result?.Differences ?? [];
        var found = differences.Where(IsFound).ToList();
        foreach (var filter in Filters)
            filter.Take(GetStateText(filter.State), GetShortStateText(filter.State), found.Count(difference => difference.State == filter.State),
                differences.Any(difference => difference.State == filter.State));

        // What was not read is not a difference: it is always shown, and never counted with them.
        var shown = found.Where(difference => Filters.First(filter => filter.State == difference.State).IsShown).ToList();
        _shownCount = shown.Count;
        _hiddenCount = found.Count - shown.Count;
        foreach (var section in shown.Concat(_result?.UnreadParts.Where(IsFound) ?? []).GroupBy(GetSectionName))
        {
            var isUnread = _result!.UnreadParts.Contains(section.First());
            var count = section.Count();
            var heading = CreateSectionRow(section.Key, count, !isUnread ? GetCountText(count) : count == 1 ? "1 part" : $"{count} parts");
            heading.Differences = isUnread ? [] : section.ToList();
            rows.Add(heading);
            if (!heading.IsExpanded)
                continue;

            foreach (var item in section.GroupBy(GetOwnerName))
            {
                var parts = item.Where(difference => difference.OwnerName is not null).ToList();
                var row = CreateObjectRow(item.Key, item.First(), item.FirstOrDefault(difference => difference.OwnerName is null), parts.Count);
                row.Differences = isUnread ? [] : item.ToList();
                row.Parts = parts.Select(CreatePartRow).ToList();
                rows.Add(row);
                if (row.IsExpanded)
                    rows.AddRange(row.Parts);
            }
        }
        foreach (var row in rows.Concat(rows.Where(row => !row.IsExpanded).SelectMany(row => row.Parts)))
        {
            row.ShowChoice(GetChoice(row));
            row.ChoiceRequested += Choose;
        }
        return rows;
    }

    // All the numbers of the page count differences, so they can be added and compared.
    private static string GetCountText(int count) => count == 1 ? "1 difference" : $"{count} differences";

    private static string GetExpandedText(bool isExpanded) => isExpanded ? "expanded" : "collapsed";

    private ComparisonRowViewModel CreateSectionRow(string name, int count, string countText)
    {
        var isExpanded = IsExpanded(name, 0);
        return new ComparisonRowViewModel
        {
            Key = name,
            Name = name,
            Count = count,
            HasParts = true,
            IsExpanded = isExpanded,
            Description = $"{name}, {countText}, {GetExpandedText(isExpanded)}"
        };
    }

    private string GetSectionName(IDifference difference) =>
        _result!.UnreadParts.Contains(difference) ? "Not completely read" : difference.GroupName;

    /// <param name="own">The difference of the object itself, or null when only its parts are different.</param>
    private ComparisonRowViewModel CreateObjectRow(string name, IDifference any, IDifference? own, int partCount)
    {
        var kind = any.OwnerKind ?? any.Kind;
        var key = $"{kind} {name}";
        var isExpanded = partCount > 0 && IsExpanded(key, 1);
        var more = own is null || partCount == 0 ? "" : $", {partCount} more inside";
        var description = $"{key}, {(own is null ? GetCountText(partCount) : GetResultText(own, GetStateText))}{more}";
        return new ComparisonRowViewModel
        {
            Difference = own,
            Key = key,
            Name = name,
            Level = 1,
            Result = own is null ? "" : GetResultText(own, GetShortStateText),
            Count = partCount == 0 ? null : partCount + (own is null ? 0 : 1),
            State = own?.State,
            HasParts = partCount > 0,
            IsExpanded = isExpanded,
            Description = partCount == 0 ? description : $"{description}, {GetExpandedText(isExpanded)}"
        };
    }

    private ComparisonRowViewModel CreatePartRow(IDifference difference) => new()
    {
        Difference = difference,
        Differences = [difference],
        Key = GetTitle(difference),
        Kind = difference.Kind,
        Name = difference.Name,
        Level = 2,
        Result = GetResultText(difference, GetShortStateText),
        State = difference.State,
        Description = $"{GetTitle(difference)}, {GetResultText(difference, GetStateText)}"
    };

    private static string GetResultText(IDifference difference, Func<DifferenceEnum, string> getText) =>
        getText(difference.State) + (difference.IsMinor ? " (minor)" : "");

    // Full name of the table, or of the object itself when nothing contains it.
    private static string GetOwnerName(IDifference difference)
    {
        var name = difference.OwnerName ?? difference.Name;
        return difference.SchemaName.Length == 0 ? name : $"{difference.SchemaName}.{name}";
    }

    private static string GetTitle(IDifference difference) => difference.OwnerName is null
        ? $"{difference.Kind} {GetOwnerName(difference)}"
        : $"{difference.Kind} {difference.Name} of {GetOwnerName(difference)}";

    #endregion

    #region Script

    // By their names, so a new analysis keeps the choices.
    private ISet<string> _notChosen = new HashSet<string>();

    /// <summary>The script that gives the chosen differences to the compared database.</summary>
    public MigrationScriptViewModel Script { get; set; }

    public bool CanCreateScript => !Script.IsOpen && _result?.Differences.Count > 0;

    public string CreateScriptText => $"Create script for {Shorten(_compared?.Name)}";

    public string CreateScriptDescription => $"Write the SQL script that changes \"{_compared?.Name}\" to match \"{_reference?.Name}\". Nothing is run.";

    /// <summary>The choices are only useful for a script.</summary>
    public bool CanChoose => Script is { IsOpen: true, IsAvailable: true } && _result?.Differences.Count > 0;

    /// <summary>All the choices, even the ones that the search or the filters hide.</summary>
    public string ChoiceText => CanChoose ? $"{Chosen.Count} of {GetCountText(_result!.Differences.Count)} in the script" : "";

    private IList<IDifference> Chosen => _result?.Differences.Where(difference => !_notChosen.Contains(GetTitle(difference))).ToList() ?? [];

    public Task OpenScriptAsync()
    {
        if (!CanCreateScript)
            return Task.CompletedTask;

        _notChosen.Clear();
        foreach (var row in Rows.Concat(Rows.SelectMany(row => row.Parts)))
            row.ShowChoice(GetChoice(row));
        return Script.OpenAsync(_compared!.Name, SqlSyntax, GetWriter());
    }

    /// <summary>The user has nothing more to choose when the comparison finds nothing more.</summary>
    private Task FollowScriptAsync()
    {
        if (_isClosed || !Script.IsOpen)
            return Task.CompletedTask;

        var writer = GetWriter();
        if (writer is not null || Script.HasUnsavedChanges)
            return Script.TakeAsync(_compared?.Name ?? "", SqlSyntax, writer);

        Script.Close();
        return Task.CompletedTask;
    }

    private Func<string?>? GetWriter()
    {
        if (_result is not { Differences.Count: > 0 } result || _reference is null || _compared is null)
            return null;

        var (reference, compared, chosen) = (_reference.Database, _compared.Database, Chosen);
        return () => chosen.Count == 0 ? "" : _migrations.WriteScript(reference, compared, result, chosen);
    }

    private bool? GetChoice(ComparisonRowViewModel row)
    {
        var count = row.Differences.Count(difference => !_notChosen.Contains(GetTitle(difference)));
        return count == row.Differences.Count ? true : count == 0 ? false : null;
    }

    private async void Choose(ComparisonRowViewModel changed, bool isChosen)
    {
        foreach (var title in changed.Differences.Select(GetTitle))
        {
            if (isChosen)
                _notChosen.Remove(title);
            else
                _notChosen.Add(title);
        }

        foreach (var row in Rows.Concat(Rows.SelectMany(row => row.Parts)))
            row.ShowChoice(GetChoice(row));
        ShowChoices();
        await FollowScriptAsync();
    }

    private void ShowChoices()
    {
        foreach (var name in new[] { nameof(CanCreateScript), nameof(CanChoose), nameof(ChoiceText) })
            NotifyChange(name);
    }

    #endregion

    #region Selected difference

    private IDifference? Selected => _selectedRow?.Difference;

    public bool HasSelection => _selectedRow is not null;

    /// <summary>False for an object that is the same itself. Its parts tell the differences.</summary>
    public bool HasDetails => Selected is not null;

    /// <summary>The different parts of the selected object, when it is the same itself.</summary>
    public IList<ComparisonRowViewModel> Parts => HasDetails ? [] : _selectedRow?.Parts ?? [];

    public string Title => Selected is { } difference ? GetTitle(difference) : _selectedRow?.Key ?? "";

    /// <summary>What the difference means, in one sentence with the names of the databases.</summary>
    public string Explanation => Selected switch
    {
        null when _selectedRow is { Level: 0 } => "Select a line of this section to see what is different.",
        null when _selectedRow is not null => "It exists in both databases, but these parts are not the same. Select one to see what is different.",
        null => "",
        { State: DifferenceEnum.OnlyInReference } => $"It exists in \"{_reference!.Name}\", but not in \"{_compared!.Name}\".",
        { State: DifferenceEnum.OnlyInCompared } => $"It exists in \"{_compared!.Name}\", but not in \"{_reference!.Name}\".",
        { State: DifferenceEnum.NotComparable } difference => $"Cannot be compared. {difference.Reason}",
        { IsMinor: true } => "It exists in both databases. Only a detail without effect on the data is different.",
        _ => "It exists in both databases, but it is not the same."
    };

    /// <summary>The different ones are first.</summary>
    public IList<ComparisonPropertyDto> Properties => Selected?.Properties.Where(property => !property.IsText || !HasText(property))
        .Select(CreateProperty).OrderByDescending(property => property.IsDifferent).ToList() ?? [];

    private ComparisonPropertyDto CreateProperty(IPropertyDifference property)
    {
        var reference = GetValueText(property.ReferenceValue, property.IsReferenceRead, DifferenceEnum.OnlyInCompared);
        var compared = GetValueText(property.ComparedValue, property.IsComparedRead, DifferenceEnum.OnlyInReference);

        // Everything is different in an object of only one database, so nothing stands out.
        var isDifferent = property.State == PropertyStateEnum.Different && Selected!.State is not (DifferenceEnum.OnlyInReference or DifferenceEnum.OnlyInCompared);
        return new ComparisonPropertyDto
        {
            Name = property.Name,
            ReferenceText = reference,
            ComparedText = compared,
            IsDifferent = isDifferent,
            Description = $"{property.Name}{(isDifferent ? ", different" : "")}. {_reference!.Name}: {reference}. {_compared!.Name}: {compared}."
        };
    }

    private string GetValueText(string? value, bool isRead, DifferenceEnum missing) =>
        Selected!.State == missing ? "" : isRead ? value ?? "None" : "Not read";

    // Without any text, "Not read" is enough.
    private static bool HasText(IPropertyDifference property) => property.ReferenceValue is not null || property.ComparedValue is not null;

    /// <summary>The SQL texts of the selected object, line by line, or null.</summary>
    public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)>? Lines =>
        Selected?.Properties.FirstOrDefault(property => property.IsText && HasText(property)) is { } text ? _comparisons.CompareLines(text) : null;

    /// <summary>The SQL dialect of both databases, or null.</summary>
    public ISqlSyntax? SqlSyntax { get; set; }

    #endregion

    // An empty name means all the properties.
    private void NotifyChange(string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _isClosed = true;
        _analysis.Started -= ShowStart;
        _analysis.Completed -= FollowAnalysis;
    }
}
