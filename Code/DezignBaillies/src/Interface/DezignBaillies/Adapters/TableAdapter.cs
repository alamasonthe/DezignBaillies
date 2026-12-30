using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Adapters;

/// <summary>Converts the tables of a database into rows.</summary>
public static class TableAdapter
{
    /// <param name="ids">Id of each table in the diagrams.</param>
    /// <param name="users">What uses each table.</param>
    public static IList<TableItemViewModel> CreateItems(IDatabaseStructure structure, IDictionary<ITable, string> ids, IDictionary<ITable, IList<ITableUser>> users)
    {
        var hasSeveralSchemas = structure.Schemas.Count(schema => schema.Tables.Count > 0) > 1;
        return structure.Schemas.SelectMany(schema => schema.Tables)
            .Select(table => new TableItemViewModel
            {
                Table = table,
                Id = ids[table],
                UserCount = users.TryGetValue(table, out var tableUsers) ? tableUsers.Count : 0,
                Name = hasSeveralSchemas ? $"{table.SchemaName}.{table.Name}" : table.Name
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
