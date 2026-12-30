using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;

namespace Unit;

/// <summary>Builds a structure from short descriptions, for example "Orders: Id, CustomerId > Customers".</summary>
internal static class TestStructure
{
    internal static IDatabaseStructure Create(params string[] tables)
    {
        var factory = new EntityFactory();
        var descriptions = tables.Select(table => table.Split(':')).ToList();
        var created = descriptions.Select(parts =>
        {
            var columns = GetColumns(parts).Select(column => factory.CreateColumn(column[0], "INTEGER", false)).ToList();
            return factory.CreateTable("main", parts[0], columns, factory.CreatePrimaryKey(null, [columns[0]]), []);
        }).ToDictionary(table => table.Name);

        foreach (var parts in descriptions)
        {
            var table = created[parts[0]];
            foreach (var (index, column) in GetColumns(parts).Index().Where(item => item.Item.Length > 1))
            {
                var target = created[column[1]];
                table.ForeignKeys.Add(factory.CreateForeignKey($"FK_{index}", target, [(table.Columns[index], target.Columns[0])]));
            }
        }

        return factory.CreateDatabaseStructure([factory.CreateSchema(null, "main", created.Values.ToList(), [], [], [])]);
    }

    private static IEnumerable<string[]> GetColumns(string[] parts) =>
        parts[1].Split(',').Select(column => column.Split('>', StringSplitOptions.TrimEntries));
}
