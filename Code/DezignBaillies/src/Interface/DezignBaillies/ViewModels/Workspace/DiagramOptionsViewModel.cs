using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>How the diagrams of a database look: their layout, the columns, the types and the marks that they show. The choices are saved for the next opening.</summary>
public class DiagramOptionsViewModel(IDatabase database, DiagramSelectionViewModel selection, DiagramService diagrams, IDisplayModelService displayModels)
    : INotifyPropertyChanged
{
    private (IDiagramOptions Options, DiagramColumnDisplayEnum Columns) _default;
    private (IDiagramOptions Options, ColumnDisplayViewModel Columns)? _saved;
    private Task _saving = Task.CompletedTask;
    private ColumnDisplayViewModel? _columnDisplay;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>A choice is another one, so the page must be refreshed.</summary>
    public event Action? Changed;

    /// <summary>The diagram must follow the choice.</summary>
    public event Action? DiagramRequested;

    /// <summary>Gives the reason why the settings cannot be read or saved.</summary>
    public event Action<string>? Failed;

    /// <summary>The layout, the types and the marks for the generator. Null until the first structure is read.</summary>
    public IDiagramOptions? Current { get; set; }

    /// <summary>The columns chosen by the user, even when the present diagram cannot show them.</summary>
    public ColumnDisplayViewModel ChosenColumnDisplay
    {
        get => _columnDisplay ?? AvailableColumnDisplays[0];
        set => _columnDisplay = value;
    }

    public DiagramLayoutEnum Layout
    {
        get => Current?.Layout ?? DiagramLayoutEnum.Horizontal;
        set => ChangeOptions(value, ShowTypes, Marks);
    }

    public bool IsHorizontal
    {
        get => Layout == DiagramLayoutEnum.Horizontal;
        set => ChooseLayout(DiagramLayoutEnum.Horizontal, value);
    }

    public bool IsVertical
    {
        get => Layout == DiagramLayoutEnum.Vertical;
        set => ChooseLayout(DiagramLayoutEnum.Vertical, value);
    }

    // The screen also tells which layout is left.
    private void ChooseLayout(DiagramLayoutEnum layout, bool isChosen)
    {
        if (isChosen)
            Layout = layout;
    }

    /// <summary>Whether the tables show the type of their columns.</summary>
    public bool ShowTypes
    {
        get => Current?.ShowTypes ?? true;
        set => ChangeOptions(Layout, value, Marks);
    }

    /// <summary>The types have no place without the columns, but the choice stays for their return.</summary>
    public bool CanShowTypes => selection.HasSelection && ColumnDisplay.Display != DiagramColumnDisplayEnum.None;

    /// <summary>Whether the user sees and changes their favorite columns in the diagram.</summary>
    public bool ShowFavorites
    {
        get => Marks.Contains(DiagramColumnMarkEnum.Favorite);
        set => ShowMark(DiagramColumnMarkEnum.Favorite, value);
    }

    /// <summary>Whether the user sees and changes the favorite columns of the perspective in the diagram.</summary>
    public bool ShowPerspectiveFavorites
    {
        get => Marks.Contains(DiagramColumnMarkEnum.PerspectiveFavorite);
        set => ShowMark(DiagramColumnMarkEnum.PerspectiveFavorite, value);
    }

    // The kinds of marks chosen by the user, always in the same order.
    private IList<DiagramColumnMarkEnum> Marks => Current?.Marks ?? Enum.GetValues<DiagramColumnMarkEnum>();

    private void ShowMark(DiagramColumnMarkEnum mark, bool isShown) =>
        ChangeOptions(Layout, ShowTypes, Enum.GetValues<DiagramColumnMarkEnum>().Where(item => item == mark ? isShown : Marks.Contains(item)).ToList());

    public IList<ColumnDisplayViewModel> AvailableColumnDisplays { get; set; } =
    [
        new() { Display = DiagramColumnDisplayEnum.All, Name = "All columns", IconName = "ic_fluent_text_bullet_list_square_20_regular" },
        new() { Display = DiagramColumnDisplayEnum.Keys, Name = "Keys only", IconName = "ic_fluent_key_20_regular" },
        new() { Display = DiagramColumnDisplayEnum.KeysAndFavorites, Name = "Keys and favorites", IconName = "ic_fluent_star_line_horizontal_3_20_regular" },
        new() { Display = DiagramColumnDisplayEnum.KeysAndAllFavorites, Name = "Keys and all favorites", IconName = "ic_fluent_bookmark_multiple_20_regular" },
        new() { Display = DiagramColumnDisplayEnum.KeysAndUsedColumns, Name = "Keys and used columns", IconName = "ic_fluent_code_20_regular" },
        new() { Display = DiagramColumnDisplayEnum.None, Name = "No columns", IconName = "ic_fluent_slide_text_title_20_regular" }
    ];

    /// <summary>
    /// The columns that the tables show. Without perspective, its favorites are not shown, but this choice returns with the next perspective.
    /// In the same way, the used columns need a view, a stored procedure or a function.
    /// </summary>
    public ColumnDisplayViewModel ColumnDisplay
    {
        get => ChosenColumnDisplay.Display switch
        {
            DiagramColumnDisplayEnum.KeysAndAllFavorites when !selection.HasPerspective => Find(DiagramColumnDisplayEnum.KeysAndFavorites),
            DiagramColumnDisplayEnum.KeysAndUsedColumns when !selection.HasSource => Find(DiagramColumnDisplayEnum.Keys),
            _ => ChosenColumnDisplay
        };
        set
        {
            if (!selection.HasSelection || !value.IsAvailable)
                return;

            var previous = ColumnDisplay;
            ChosenColumnDisplay = value;
            Changed?.Invoke();
            if (value != previous)
                DiagramRequested?.Invoke();
            else
                Save(Current!, value);
        }
    }

    private ColumnDisplayViewModel Find(DiagramColumnDisplayEnum display) => AvailableColumnDisplays.First(item => item.Display == display);

    /// <summary>The present choice, for the screen readers.</summary>
    public string ColumnDisplayText => $"Columns: {ColumnDisplay.Name}";

    private void ChangeOptions(DiagramLayoutEnum layout, bool showTypes, IList<DiagramColumnMarkEnum> marks)
    {
        if (!selection.HasSelection || (layout == Layout && showTypes == ShowTypes && marks.SequenceEqual(Marks)))
            return;

        Current = diagrams.CreateOptions(layout, showTypes, marks);
        DiagramRequested?.Invoke();
    }

    /// <summary>Takes the settings of the application.</summary>
    public void TakeDefault(IDiagramOptions options, DiagramColumnDisplayEnum columns) => _default = (options, columns);

    /// <summary>Reads the settings of the database. Without them, it follows the ones of the application until the user changes something.</summary>
    public async Task LoadAsync()
    {
        IDisplaySettings? settings = null;
        try
        {
            settings = await displayModels.GetSettingsAsync(database);
        }
        catch (Exception error)
        {
            Failed?.Invoke($"The display settings could not be read: {error.Message}");
        }

        Current = settings is null ? _default.Options : diagrams.CreateOptions(settings.Layout, settings.ShowTypes, settings.Marks);
        ChosenColumnDisplay = Find(settings?.ColumnDisplay ?? _default.Columns);
        _saved = (Current, ChosenColumnDisplay);
    }

    /// <summary>Called when the diagram is shown, so a choice that cannot be drawn never returns at the next opening.</summary>
    public void Save(IDiagramOptions options, ColumnDisplayViewModel columns)
    {
        if (_saved == (options, columns))
            return;

        _saved = (options, columns);
        _saving = SaveAsync(_saving, options, columns.Display);
    }

    // The choices are saved one after the other.
    private async Task SaveAsync(Task previous, IDiagramOptions options, DiagramColumnDisplayEnum columns)
    {
        await previous;
        try
        {
            await displayModels.SaveSettingsAsync(database, options, columns);
        }
        catch (Exception error)
        {
            Failed?.Invoke($"The display settings could not be saved: {error.Message}");
        }
    }

    /// <summary>Returns to the choices of a previous request.</summary>
    public void Return(DiagramRequestViewModel request)
    {
        Current = request.Options;
        ChosenColumnDisplay = request.ColumnDisplay;
    }

    /// <summary>Refreshes every property on the screen.</summary>
    public void Refresh()
    {
        foreach (var item in AvailableColumnDisplays)
        {
            item.IsSelected = item == ColumnDisplay;
            item.IsAvailable = item.Display switch
            {
                DiagramColumnDisplayEnum.KeysAndAllFavorites => selection.HasPerspective,
                DiagramColumnDisplayEnum.KeysAndUsedColumns => selection.HasSource,
                _ => true
            };
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }
}
