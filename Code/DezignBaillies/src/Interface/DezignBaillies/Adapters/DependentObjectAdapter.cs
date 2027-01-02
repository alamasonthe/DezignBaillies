using DezignBaillies.Contracts.Structure;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Adapters;

/// <summary>Converts the views, the stored procedures or the functions of a database into rows.</summary>
public static class DependentObjectAdapter
{
    /// <param name="findTables">Gives the tables that an object uses, or null when they are not known.</param>
    /// <param name="tables">The rows of the tables of the same structure.</param>
    public static IList<DependentItemViewModel> CreateItems(IDatabaseStructure structure, Func<IDatabaseStructure, IEnumerable<IDependentObject>> getObjects,
        Func<IDependentObject, IList<ITable>?> findTables, IList<TableItemViewModel> tables)
    {
        var items = tables.ToDictionary(item => item.Table);
        var objects = getObjects(structure).ToList();
        var hasSeveralSchemas = structure.Tables.Select(table => table.SchemaName).Concat(objects.Select(source => source.SchemaName)).Distinct().Count() > 1;
        return objects
            .Select(source => new DependentItemViewModel
            {
                Source = source,
                TextsError = structure.TextsError,
                Name = hasSeveralSchemas ? $"{source.SchemaName}.{source.Name}" : source.Name,
                Tables = findTables(source)?.Select(table => items[table]).ToList()
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
