using System.ComponentModel;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>
/// Two saved databases chosen by the user, and what is not the same in them.
/// It coordinates the list, the details and the choices for the script, which never call it. Every text goes from the reference to the compared database.
/// </summary>
public sealed class ComparisonViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabaseComparisonService _comparisons;
    private DatabaseListViewModel _databases;
    private AnalysisService _analysis;
    private ISqlSyntaxService _syntaxes;
    private StatusService _status;
    private DatabaseItemViewModel? _reference;
    private DatabaseItemViewModel? _compared;
    private IDatabaseComparison? _result;
    private string? _error;
    private IList<int?> _alertDatabases = [];
    private bool _isAlertHidden;
    private bool _isComparing;
    private bool _isAnalyzing;
    private bool _isClosed;
    private int _lastRequest;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ComparisonViewModel(IDatabaseComparisonService comparisons, DatabaseListViewModel databases, AnalysisService analysis, ISqlSyntaxService syntaxes,
        IDatabaseMigrationService migrations, MigrationScriptViewModel script, StatusService status)
    {
        _comparisons = comparisons;
        _databases = databases;
        _analysis = analysis;
        _syntaxes = syntaxes;
        _status = status;
        Choices = new ScriptChoicesViewModel(migrations, script);
        List = new DifferenceListViewModel(Choices);
        List.PropertyChanged += FollowList;
        Details = new DifferenceDetailsViewModel(comparisons);
        _analysis.Started += ShowStart;
        _analysis.Completed += FollowAnalysis;
    }

    public DifferenceListViewModel List { get; set; }

    public DifferenceDetailsViewModel Details { get; set; }

    public ScriptChoicesViewModel Choices { get; set; }

    // The details always show the selected line, and the message tells why the list is empty.
    private void FollowList(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != "")
            return;

        Details.Show(List.SelectedRow);
        NotifyChange(nameof(Message));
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

            Choices.Reset();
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
            Choices.Reset();
            if (value is not null)
                _ = CompareAsync();
        }
    }

    /// <summary>Reads the list of the databases again and keeps the choices that still exist.</summary>
    /// <param name="openedId">The database to propose as the reference, or null.</param>
    public async Task RefreshAsync(int? openedId = null)
    {
        var (databases, error) = await _databases.LoadAsync();
        if (_isClosed)
            return;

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

        Choices.Reset();
        var previous = _reference!.Database.Id;
        _reference = _compared;
        ChooseCompared(previous);
        return CompareAsync();
    }

    #endregion

    #region Analysis

    public bool CanGetStructure => CanSwap && !IsAnalyzing;

    private bool IsAnalyzing => _isAnalyzing || (_reference is not null && _analysis.IsRunning(_reference.Database)) || (_compared is not null && _analysis.IsRunning(_compared.Database));

    public string AnalyzeText => IsAnalyzing ? "Analyzing..." : "Analyze both";

    /// <summary>Reads the two databases again.</summary>
    public async Task GetStructureAsync()
    {
        if (!CanGetStructure)
            return;

        _isAnalyzing = true;
        NotifyChange();
        await Task.WhenAll(_analysis.GetStructureAsync(_reference!.Database), _analysis.GetStructureAsync(_compared!.Database));
        _isAnalyzing = false;

        // A structure that could not be read is still the old one.
        if (_analysis.GetError(_reference!.Database) is null && _analysis.GetError(_compared!.Database) is null)
            _isAlertHidden = true;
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
                .Where(side => side.IsOld && side.Item is not null).Select(side => $"\"{side.Item!.Name}\"").ToList();
            return old.Count == 0 ? ""
                : $"{string.Join(" and ", old)} {(old.Count == 1 ? "was" : "were")} analyzed by an older version of the application, so some differences may be missing.";
        }
    }

    /// <summary>Every new pair of databases shows when they were read, until the user hides it or reads them again. They are compared all the same.</summary>
    public bool IsAlertShown => !_isAlertHidden && _reference is { IsAnalyzed: true } && _compared is { IsAnalyzed: true };

    /// <summary>The alert has the same button to read the databases again.</summary>
    public bool IsAnalyzeShown => !IsAlertShown;

    public string AlertText => IsAlertShown
        ? $"{_reference!.Name} was analyzed {_reference.ReadDateText}, {_compared!.Name} {_compared.ReadDateText}. Changes made since then are not shown. {OldAnalysisText}".TrimEnd()
        : "";

    public void HideAlert()
    {
        _isAlertHidden = true;
        NotifyChange();
    }

    // The same two databases in the other direction are not a new pair.
    private void FollowPair()
    {
        IList<int?> databases = new[] { _reference?.Database.Id, _compared?.Database.Id }.Order().ToList();
        if (databases.SequenceEqual(_alertDatabases))
            return;

        _alertDatabases = databases;
        _isAlertHidden = false;
    }

    #endregion

    #region Comparison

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
                return $"{string.Join(" and ", missing)} {(missing.Count == 1 ? "was" : "were")} never analyzed. Select \"Analyze both\".";
            if (_isComparing)
                return "Comparing...";
            if (_result is null)
                return "";
            if (_result.Differences.Count == 0 && _result.UnreadParts.Count == 0)
                return $"No difference. \"{_reference.Name}\" and \"{_compared.Name}\" have the same structure.";
            return List.Rows.Count == 0 ? "No differences match your search and your choices." : "";
        }
    }

    /// <summary>Tells that the comparison is not complete, or an empty text.</summary>
    public string Notice => _result?.UnreadParts.Count > 0 && (!IsAlertShown || OldAnalysisText.Length == 0) ? "Some parts could not be compared: see the end of the list." : "";

    private string CountText => _result!.Differences.Count switch
    {
        0 => _result.UnreadParts.Count == 0 ? "No difference." : "No difference in what could be read.",
        1 => "1 difference in total.",
        var count => $"{count} differences in total."
    };

    private async Task CompareAsync()
    {
        var request = ++_lastRequest;
        FollowPair();
        _result = null;
        _isComparing = _reference is { IsAnalyzed: true } && _compared is { IsAnalyzed: true };
        Choices.Take(_reference?.Database, _compared?.Database);
        List.Clear();
        NotifyChange();
        if (!_isComparing)
        {
            if (!_isClosed)
                await Choices.FollowScriptAsync();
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
        var syntax = _syntaxes.GetSyntax(reference.Database);
        (Details.ReferenceName, Details.ComparedName, Details.SqlSyntax) = (reference.Name, compared.Name, syntax);
        Choices.Take(result, syntax);
        List.Show(result, reference.Name, compared.Name);
        NotifyChange();
        if (result is not null)
            _status.Show($"\"{reference.Name}\" compared with \"{compared.Name}\". {CountText}");
        await Choices.FollowScriptAsync();
    }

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
