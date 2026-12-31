namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The objects of the documentation, by chapter. The list on the left and the overview each have their own open chapter.</summary>
public sealed class DocumentedListViewModel : ObjectSectionsViewModel
{
    private IList<(string Title, IList<ListItemViewModel> Items)> _chapters = [];

    /// <summary>Takes the chapters of a new documentation. The open one stays.</summary>
    public void Take(IList<(string Title, IList<ListItemViewModel> Items)> chapters)
    {
        _chapters = chapters;
        ShowRows();
    }

    /// <summary>Opens the chapter of an object and goes to its row. During a search, an object that does not match has no row.</summary>
    public void GoTo(DocumentedItemViewModel item)
    {
        var title = _chapters.First(chapter => chapter.Items.Contains(item)).Title;
        if (!IsSearching && Rows.First(row => row.Key == title) is { IsExpanded: false } heading)
            Expand(heading, true);
        if (Rows.FirstOrDefault(row => row.Item == item) is { } found && SelectedRow != found)
            SelectedRow = found;
    }

    protected override IList<(string Title, IList<ListItemViewModel> Items)> GetSections() => _chapters;
}
