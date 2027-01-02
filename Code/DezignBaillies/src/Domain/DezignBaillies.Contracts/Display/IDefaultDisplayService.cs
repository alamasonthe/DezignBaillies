using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Display;

/// <summary>What the settings ask to show when a database opens.</summary>
public interface IDefaultDisplayService
{
    /// <summary>
    /// Tells whether a database has too many tables to be drawn without a request of the user.
    /// The limit comes from the settings. It is 50 tables when it is missing or invalid.
    /// </summary>
    Task<bool> IsLargeAsync(IDatabaseStructure structure);

    /// <summary>Returns the columns to show when a database opens. It comes from the settings. All the columns are shown when it is missing or invalid.</summary>
    Task<DiagramColumnDisplayEnum> GetDefaultColumnDisplayAsync();
}
