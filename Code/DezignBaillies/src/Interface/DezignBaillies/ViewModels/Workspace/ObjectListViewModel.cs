namespace DezignBaillies.ViewModels.Workspace;

/// <summary>All the objects of an opened database, by kind. The search also finds the perspectives, which have their own place under this list.</summary>
/// <param name="objects">The views, the stored procedures and the functions.</param>
public sealed class ObjectListViewModel(TableListViewModel tables, IList<DependentListViewModel> objects, PerspectivesViewModel perspectives)
    : ObjectSectionsViewModel
{
    public override string Search
    {
        get => base.Search;
        set
        {
            perspectives.Search = value;
            base.Search = value;
        }
    }

    public override bool HasNoMatch => base.HasNoMatch && perspectives.MatchingItems.Count == 0;

    /// <summary>What is not known about the objects of the open section, or null.</summary>
    public string? Notice => IsSearching ? null
        : OpenName == TableListViewModel.Title ? tables.UsersNotice
        : objects.FirstOrDefault(list => list.Title == OpenName)?.Notice;

    /// <summary>Takes the objects of a new analysis.</summary>
    public void Renew() => ShowRows();

    protected override IList<(string Title, IList<ListItemViewModel> Items)> GetSections() => objects
        .Select(list => (list.Title, Items: (IList<ListItemViewModel>)list.Items.ToList<ListItemViewModel>()))
        .Prepend((TableListViewModel.Title, tables.Items.ToList<ListItemViewModel>()))
        .ToList();
}
