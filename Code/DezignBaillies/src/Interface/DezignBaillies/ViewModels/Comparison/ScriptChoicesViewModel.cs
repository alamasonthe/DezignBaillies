using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>The differences that the user wants in the script, and the script itself, which follows these choices.</summary>
public class ScriptChoicesViewModel : INotifyPropertyChanged
{
    private IDatabaseMigrationService _migrations;
    private IDatabase? _reference;
    private IDatabase? _compared;
    private IDatabaseComparison? _result;
    private ISqlSyntax? _syntax;

    // By their names, so a new analysis keeps the choices.
    private ISet<string> _notChosen = new HashSet<string>();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Other differences are in the script.</summary>
    public event Action? Changed;

    public ScriptChoicesViewModel(IDatabaseMigrationService migrations, MigrationScriptViewModel script)
    {
        _migrations = migrations;
        Script = script;
        Script.PropertyChanged += (_, _) => ShowChoices();
    }

    /// <summary>Two other databases: all their differences are in the script again.</summary>
    public void Reset() => _notChosen.Clear();

    /// <summary>Takes the databases without result, before their comparison.</summary>
    public void Take(IDatabase? reference, IDatabase? compared)
    {
        (_reference, _compared, _result) = (reference, compared, null);
        NotifyChange();
    }

    /// <param name="syntax">The SQL dialect of both databases, or null.</param>
    public void Take(IDatabaseComparison? result, ISqlSyntax? syntax)
    {
        (_result, _syntax) = (result, syntax);
        NotifyChange();
    }

    /// <summary>The script that gives the chosen differences to the compared database.</summary>
    public MigrationScriptViewModel Script { get; set; }

    public bool CanCreateScript => !Script.IsOpen && _result?.Differences.Count > 0;

    public string CreateScriptText => GetCreateText(DifferenceAdapter.Shorten(_reference?.Name), DifferenceAdapter.Shorten(_compared?.Name));

    /// <summary>The same text with the full names.</summary>
    public string CreateScriptFullText => GetCreateText(_reference?.Name, _compared?.Name);

    public string CreateScriptDescription => $"{CreateScriptFullText}\nThe script changes \"{_compared?.Name}\" to match \"{_reference?.Name}\". Nothing is run.";

    private static string GetCreateText(string? source, string? target) => $"Create migration script from {source} to {target}";

    /// <summary>The choices are only useful for a script.</summary>
    public bool CanChoose => Script is { IsOpen: true, IsAvailable: true } && _result?.Differences.Count > 0;

    /// <summary>All the choices, even the ones that the search or the filters hide.</summary>
    public string ChoiceText => CanChoose ? $"{Chosen.Count} of {DifferenceAdapter.GetCountText(_result!.Differences.Count)} in the script" : "";

    private IList<IDatabaseObjectDifference> Chosen => _result?.Differences.Where(difference => !_notChosen.Contains(DifferenceAdapter.GetTitle(difference))).ToList() ?? [];

    public Task OpenScriptAsync()
    {
        if (!CanCreateScript)
            return Task.CompletedTask;

        _notChosen.Clear();
        Changed?.Invoke();
        return Script.OpenAsync(_reference!.Name, _compared!.Name, _syntax, GetWriter());
    }

    /// <summary>The user has nothing more to choose when the comparison finds nothing more.</summary>
    public Task FollowScriptAsync()
    {
        if (!Script.IsOpen)
            return Task.CompletedTask;

        var writer = GetWriter();
        if (writer is not null || Script.HasUnsavedChanges)
            return Script.TakeAsync(_reference?.Name ?? "", _compared?.Name ?? "", _syntax, writer);

        Script.Close();
        return Task.CompletedTask;
    }

    private Func<string?>? GetWriter()
    {
        if (_result is not { Differences.Count: > 0 } result || _reference is null || _compared is null)
            return null;

        var (reference, compared, chosen) = (_reference, _compared, Chosen);
        return () => chosen.Count == 0 ? "" : _migrations.WriteScript(reference, compared, result, chosen);
    }

    /// <returns>Null when only some of the differences of the line are in the script.</returns>
    public bool? GetChoice(ComparisonRowViewModel row)
    {
        var count = row.Differences.Count(difference => !_notChosen.Contains(DifferenceAdapter.GetTitle(difference)));
        return count == row.Differences.Count ? true : count == 0 ? false : null;
    }

    public async void Choose(ComparisonRowViewModel changed, bool isChosen)
    {
        foreach (var title in changed.Differences.Select(DifferenceAdapter.GetTitle))
        {
            if (isChosen)
                _notChosen.Remove(title);
            else
                _notChosen.Add(title);
        }

        Changed?.Invoke();
        ShowChoices();
        await FollowScriptAsync();
    }

    private void ShowChoices()
    {
        foreach (var name in new[] { nameof(CanCreateScript), nameof(CanChoose), nameof(ChoiceText) })
            NotifyChange(name);
    }

    // An empty name means all the properties.
    private void NotifyChange(string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
