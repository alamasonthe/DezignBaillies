using System.Collections;
using System.ComponentModel;

namespace DezignBaillies.ViewModels.Sections;

/// <summary>What the screen needs to show a list with sections, whatever its lines are.</summary>
public interface ISectionListViewModel : INotifyPropertyChanged
{
    IList Rows { get; set; }

    IList HeadingsAbove { get; set; }

    IList OpenRows { get; set; }

    IList HeadingsBelow { get; set; }

    ISectionRowViewModel? SelectedRow { get; set; }

    void Expand(ISectionRowViewModel row, bool isExpanded);
}
