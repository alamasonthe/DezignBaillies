namespace DezignBaillies.ViewModels.Workspace;

/// <summary>A view, a stored procedure or a function that uses the chosen table.</summary>
public class TableUsageViewModel
{
    public required DependentItemViewModel Item { get; set; }

    /// <summary>Name of the object that it uses to reach the table, or null.</summary>
    public string? Through { get; set; }

    public string? ThroughText => Through is null ? null : $"through {Through}";

    /// <summary>What a screen reader says.</summary>
    public string Description => Through is null ? Item.Name : $"{Item.Name}, {ThroughText}";
}
