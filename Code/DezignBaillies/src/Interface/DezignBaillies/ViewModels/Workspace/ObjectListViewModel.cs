using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>All the objects of an opened database, by kind. The search also finds the perspectives, which have their own place under this list.</summary>
/// <param name="objects">The views, the stored procedures and the functions.</param>
public sealed class ObjectListViewModel(TableListViewModel tables, IList<DependentListViewModel> objects, PerspectivesViewModel perspectives)
    : SectionListViewModel<ObjectRowViewModel>
{
    private string? _openName;

    public override string Search
    {
        get => base.Search;
        set
        {
            perspectives.Search = value;
            base.Search = value;
        }
    }

    public bool HasNoMatch => IsSearching && Rows.All(row => row.Item is null) && perspectives.MatchingItems.Count == 0;

    /// <summary>What is not known about the objects of the open section, or null.</summary>
    public string? Notice => IsSearching ? null
        : _openName == TableListViewModel.Title ? tables.UsersNotice
        : objects.FirstOrDefault(list => list.Title == _openName)?.Notice;

    /// <summary>Takes the objects of a new analysis.</summary>
    public void Renew() => ShowRows();

    protected override IList<ObjectRowViewModel> CreateRows()
    {
        var sections = objects.Select(list => (list.Title, Items: list.Items.Cast<AddableItemViewModel>().ToList()))
            .Prepend((TableListViewModel.Title, Items: tables.Items.Cast<AddableItemViewModel>().ToList()))
            .Where(section => section.Items.Count > 0)
            .ToList();
        _openName = GetOpenSection(sections.Select(section => section.Title).ToList());

        var rows = new List<ObjectRowViewModel>();
        foreach (var (title, items) in sections)
        {
            var found = items.Where(item => IsFound(item.Name)).ToList();
            var isExpanded = found.Count > 0 && (IsSearching ? IsExpanded(title) : title == _openName);
            rows.Add(new ObjectRowViewModel
            {
                Key = title,
                Name = title,
                HasParts = found.Count > 0,
                IsExpanded = isExpanded,
                CountText = IsSearching ? $"{found.Count} of {items.Count}" : $"{items.Count}"
            });
            if (isExpanded)
                rows.AddRange(found.Select(item => new ObjectRowViewModel { Key = $"{title} {item.Name}", Name = item.Name, Level = 1, Item = item }));
        }

        return rows;
    }
}
