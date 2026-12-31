using DezignBaillies.Dtos;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>An object of the documentation, in a list. It is selected while its sheet is on the screen.</summary>
public class DocumentedItemViewModel : ListItemViewModel
{
    public required DocumentedObjectDto Sheet { get; set; }
}
