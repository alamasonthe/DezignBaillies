using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The documentation of an opened database: its overview, or the sheet of one object. It always describes the entire database.</summary>
public sealed class DocumentationViewModel(IDatabase database, DocumentationService service) : INotifyPropertyChanged
{
    private IDatabaseStructure? _structure;
    private IDatabaseDocumentation? _facts;
    private bool _isWanted;
    private bool _areDetailsShown;
    private bool _isSqlShown;
    private bool _isExporting;
    private IList<DocumentedItemViewModel> _items = [];

    /// <summary>An empty name means all the properties.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The documentation of the last analysis, or null before the page is shown.</summary>
    public DocumentationDto? Documentation { get; set; }

    /// <summary>All the objects, beside the overview or the sheet.</summary>
    public DocumentedListViewModel Objects { get; set; } = new();

    /// <summary>The same objects, in the overview.</summary>
    public DocumentedListViewModel Chapters { get; set; } = new();

    /// <summary>The sheet on the screen, or null for the overview.</summary>
    public DocumentedObjectDto? Sheet { get; set; }

    public bool IsOverviewShown => Documentation is not null && Sheet is null;

    public bool IsSheetShown => Sheet is not null;

    /// <summary>What the sheet describes, for example "table, 12 columns".</summary>
    public string SheetFacts => Sheet is null ? "" : string.Join(", ", new[] { Sheet.DatabaseObjectType, Sheet.ColumnCountText }.Where(text => text.Length > 0));

    public string TechnicalDetailsTitle => $"Technical details: {Sheet?.TechnicalDetailsText}";

    public string SqlTitle => $"SQL of the {Sheet?.DatabaseObjectType}";

    public bool HasTechnicalDetails => Sheet?.TechnicalDetails.Count > 0;

    public bool HasSqlText => Sheet?.SqlText.Length > 0;

    /// <summary>Whether the technical details are unfolded. Each sheet first hides them.</summary>
    public bool AreDetailsShown
    {
        get => _areDetailsShown;
        set
        {
            _areDetailsShown = value;
            NotifyChange(nameof(AreDetailsShown));
        }
    }

    /// <summary>Whether the SQL text is unfolded. Each sheet first hides it.</summary>
    public bool IsSqlShown
    {
        get => _isSqlShown;
        set
        {
            _isSqlShown = value;
            NotifyChange(nameof(IsSqlShown));
        }
    }

    /// <summary>The formats that the user can choose for a file.</summary>
    public IList<ExportFormatDto> ExportFormats { get; set; } = ExportFormatAdapter.CreateDtos();

    public bool CanExport => Documentation is not null && !_isExporting;

    /// <summary>The page is shown, so the documentation is needed.</summary>
    public void Prepare()
    {
        _isWanted = true;
        if (Documentation is null)
            Renew();
    }

    /// <summary>Takes the structure of a new analysis, or null to use the present one with another name of the database.</summary>
    public void Take(IDatabaseStructure? structure)
    {
        _structure = structure ?? _structure;
        if (_isWanted)
            Renew();
    }

    /// <summary>Shows the sheet of an object, or the overview when it is null.</summary>
    public void Show(DocumentedObjectDto? sheet)
    {
        Sheet = sheet;
        (_areDetailsShown, _isSqlShown) = (false, false);
        foreach (var item in _items)
            if (item.IsSelected != (item.Sheet == sheet))
                item.IsSelected = item.Sheet == sheet;
        if (_items.FirstOrDefault(item => item.Sheet == sheet) is { } shown)
            Objects.GoTo(shown);
        NotifyChange("");
    }

    // The same object is found again by its kind and its name.
    private void Renew()
    {
        if (_structure is null)
            return;

        _facts = service.Create(database, _structure);
        Documentation = new DocumentationAdapter(_facts).CreateDto();
        var chapters = Documentation.Chapters
            .Select(chapter => (chapter.Title, Items: chapter.Sheets.Select(sheet => new DocumentedItemViewModel { Name = sheet.Name, Sheet = sheet }).ToList()))
            .ToList();
        _items = chapters.SelectMany(chapter => chapter.Items).ToList();
        foreach (var list in new[] { Objects, Chapters })
            list.Take(chapters.Select(chapter => (chapter.Title, (IList<ListItemViewModel>)chapter.Items.ToList<ListItemViewModel>())).ToList());
        Show(_items.FirstOrDefault(item => item.Sheet.DatabaseObjectType == Sheet?.DatabaseObjectType && item.Name == Sheet.Name)?.Sheet);
    }

    #region Export

    public string DatabaseName => database.Name;

    /// <param name="confirmReplacement">Asked when the file exists or when the folder already contains files.</param>
    /// <returns>The reason of the failure, or null when all the files are written or when the user refuses.</returns>
    public async Task<string?> ExportAsync(ExportFormatDto format, string path, Func<bool> confirmReplacement)
    {
        SetExporting(true);
        try
        {
            return await service.ExportAsync(format, _facts!, path, confirmReplacement);
        }
        finally
        {
            SetExporting(false);
        }
    }

    private void SetExporting(bool isExporting)
    {
        _isExporting = isExporting;
        NotifyChange(nameof(CanExport));
    }

    #endregion

    private void NotifyChange(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
