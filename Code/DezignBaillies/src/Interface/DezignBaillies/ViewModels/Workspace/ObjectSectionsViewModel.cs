using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A list with one section for each kind of objects of a database.</summary>
public abstract class ObjectSectionsViewModel : SectionListViewModel<ObjectRowViewModel>
{
    public virtual bool HasNoMatch => IsSearching && Rows.All(row => row.Item is null);

    /// <summary>Title of the open section, or an empty text when the user closed it.</summary>
    protected string? OpenName { get; set; }

    /// <summary>All the objects, whatever the search. A section without object is not shown.</summary>
    protected abstract IList<(string Title, IList<ListItemViewModel> Items)> GetSections();

    protected override IList<ObjectRowViewModel> CreateRows()
    {
        var sections = GetSections().Where(section => section.Items.Count > 0).ToList();
        OpenName = GetOpenSection(sections.Select(section => section.Title).ToList());

        var rows = new List<ObjectRowViewModel>();
        foreach (var (title, items) in sections)
        {
            var found = items.Where(item => IsFound(item.Name)).ToList();
            var isExpanded = found.Count > 0 && (IsSearching ? IsExpanded(title) : title == OpenName);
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
