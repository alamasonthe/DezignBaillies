using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.Display;

/// <summary>
/// The perspectives, the favorite columns and the look of the diagrams that the user prepares. Each database has its own model, but several databases can use the same one.
/// </summary>
public interface IDisplayModel
{
    int Id { get; set; }

    /// <summary>Name of its database. It stays after the removal of this database.</summary>
    string Name { get; set; }

    /// <summary>The database created with this model, or null when it was removed.</summary>
    IDatabase? Owner { get; set; }

    /// <summary>The databases that use this model at this moment, without their connection.</summary>
    IList<IDatabase> Databases { get; set; }
}
