namespace DezignBaillies.Contracts.Databases;

/// <summary>What a diagram shows: the entire database or a part of it.</summary>
public interface IDiagramContent
{
    IDatabaseStructure Structure { get; set; }

    /// <summary>
    /// Id of each table of this structure. A table keeps its id in all the contents of the same database,
    /// until the next analysis.
    /// </summary>
    IDictionary<ITable, string> TableIds { get; set; }

    /// <summary>Ids of the tables that can show more neighbors, or hide the ones they added.</summary>
    IList<string> ExplorableTables { get; set; }
}
