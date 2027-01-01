using System.ComponentModel;
using System.Windows;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>State of a panel beside the diagram. The user changes its width, hides it and shows it again.</summary>
public class PanelViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Start of the names of its settings.</summary>
    public required string Name { get; set; }

    /// <summary>What the panel shows, for the texts of its button.</summary>
    public required string Label { get; set; }

    /// <summary>Width chosen by the user. A narrow window may show less.</summary>
    public required double Width { get; set; }

    public required double SmallestWidth { get; set; }

    /// <summary>Choice of the user. It is kept while the panel has nothing to show.</summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>Whether the panel has something to show.</summary>
    public bool IsAvailable { get; set; }

    public bool IsShown { get; set; }

    /// <summary>Whether the panel also takes the place of the diagram.</summary>
    public bool IsEnlarged { get; set; }

    public string EnlargeText => IsEnlarged ? "Show the diagram again" : $"Enlarge {Label} over the diagram";

    public string EnlargeIconName => IsEnlarged ? "ic_fluent_arrow_minimize_20_regular" : "ic_fluent_arrow_maximize_20_regular";

    public double MaxWidth { get; set; } = double.PositiveInfinity;

    public double MinWidth => IsShown ? SmallestWidth : 0;

    /// <summary>Width of the column of the panel. The splitter changes it.</summary>
    public GridLength Column
    {
        get => new(IsShown ? Width : 0);
        set
        {
            if (IsShown)
                Width = value.Value;
        }
    }

    public string ToggleText => $"{(IsShown ? "Hide" : "Show")} {Label}";

    public string ResizeText => $"Resize {Label}";

    // An empty name refreshes every property.
    public void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
