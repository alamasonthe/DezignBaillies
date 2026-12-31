using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Documentation;

public class DatabaseDocumentationService(IObjectDependencyService dependencies) : IDatabaseDocumentationService
{
    public IDatabaseDocumentation Create(IDatabase database, string? databaseType, IDatabaseStructure structure)
    {
        var tables = structure.Schemas.SelectMany(schema => schema.Tables).ToList();
        var objects = structure.Schemas.SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions)).ToList();
        var specificObjects = structure.SpecificKinds.SelectMany(kind => kind.Objects);
        var references = tables.SelectMany(table => table.ForeignKeys, (table, key) => (Source: table, ForeignKey: key)).ToLookup(item => item.ForeignKey.ReferencedTable);
        var users = dependencies.FindUsers(structure);
        return new DatabaseDocumentation
        {
            DatabaseName = database.Name,
            DatabaseType = string.IsNullOrEmpty(databaseType) ? null : databaseType,
            AnalyzedAt = database.LastAnalyzedAt,
            Structure = structure,
            HasSeveralSchemas = tables.Select(table => table.SchemaName).Concat(objects.Select(item => item.SchemaName))
                .Concat(specificObjects.Select(item => item.SchemaName).Where(name => name.Length > 0)).Distinct().Count() > 1,
            References = tables.ToDictionary(table => table, IList<(ITable, IForeignKey)> (table) => references[table].ToList()),
            Users = tables.ToDictionary(table => table, table => users.TryGetValue(table, out var found) ? found : []),
            UniqueColumns = tables.SelectMany(FindUniqueColumns).ToHashSet(),
            ObjectsWithUnknownTables = objects.Where(item => dependencies.FindTables(item) is null).ToList()
        };
    }

    // Several columns are only unique together, and a filtered index leaves some rows aside.
    private static IEnumerable<IColumn> FindUniqueColumns(ITable table) =>
        table.UniqueConstraints.Where(constraint => constraint.Columns.Count == 1).Select(constraint => constraint.Columns[0])
            .Concat(table.Indexes.Where(index => index is { IsUnique: true, IsFiltered: false, Columns.Count: 1 }).Select(index => index.Columns[0].Column).OfType<IColumn>());
}
