using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class DisplaySettingsItemAdapter
{
    /// <summary>Null for the own settings of a database that is not saved yet.</summary>
    public IDisplayModel? Model { get; set; }
    public required string Name { get; set; }

    /// <summary>Read by the screen readers.</summary>
    public override string ToString() => Name;
}
