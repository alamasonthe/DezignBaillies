using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Databases;

/// <summary>One saved database in a list.</summary>
public class DatabaseItemViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public required IDatabase Database { get; set; }
    public required string Name { get; set; }

    /// <summary>Type of the database, result of its last analysis, and source of its display settings when it is another database.</summary>
    public required string Details { get; set; }
    public bool IsAnalyzed { get; set; }

    /// <summary>When the structure was read, for example "on 31/12".</summary>
    public string ReadDateText { get; set; } = "";

    /// <summary>The analysis is waiting or in progress.</summary>
    public bool IsAnalyzing { get; set; }

    /// <summary>Why the last analysis failed, or null. The details then still describe the previous one.</summary>
    public string? AnalysisError { get; set; }

    public string DetailsText => IsAnalyzing ? "Reading the structure..." : Details;
    public string ErrorText => IsAnalyzing || AnalysisError is null ? "" : $"The structure could not be read: {AnalysisError}";
    public string AnalyzeText => IsAnalyzing ? "The structure is being read" : "Read the structure again";

    /// <summary>Whether the user is working on this database.</summary>
    public bool IsOpen { get; set; }

    /// <summary>For the screen readers.</summary>
    public string Status => IsOpen ? "Open now" : "";

    /// <summary>Shows how the analysis goes, without changing anything else.</summary>
    public void TakeAnalysis(AnalysisService analysis)
    {
        IsAnalyzing = analysis.IsRunning(Database);
        AnalysisError = analysis.GetError(Database);
        NotifyChange();
    }

    /// <summary>Keeps the lines already on the screen, with their new content. The keyboard then stays where it is.</summary>
    /// <returns>The new list, in its own order.</returns>
    public static IList<DatabaseItemViewModel> Merge(IList<DatabaseItemViewModel> shown, IList<DatabaseItemViewModel> items) =>
        items.Select(item => shown.FirstOrDefault(old => old.Database.Id == item.Database.Id)?.Take(item) ?? item).ToList();

    private DatabaseItemViewModel Take(DatabaseItemViewModel item)
    {
        Database = item.Database;
        Name = item.Name;
        Details = item.Details;
        IsAnalyzed = item.IsAnalyzed;
        ReadDateText = item.ReadDateText;
        IsAnalyzing = item.IsAnalyzing;
        AnalysisError = item.AnalysisError;
        IsOpen = item.IsOpen;
        NotifyChange();
        return this;
    }

    // An empty name means all the properties.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));

    /// <summary>Read by the screen readers in a list of choices.</summary>
    public override string ToString() => Name;
}
