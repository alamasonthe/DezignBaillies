using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

/// <summary>Small structures of databases, for the tests that need tables.</summary>
public static class SampleStructures
{
    public static IDatabaseStructure CreateStructure(params string[] tables)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabaseStructure([factory.CreateSchema(null, "dbo",
            [.. tables.Select(name => factory.CreateTable("dbo", name, [], null, []))], [], [], [])]);
    }

    public static IDatabaseStructure CreateChain()
    {
        var structure = CreateStructure("Table1", "Table2", "Table3", "Table4", "Table5");
        var tables = structure.Schemas[0].Tables;
        foreach (var (target, source) in tables.Zip(tables.Skip(1)))
            source.ForeignKeys.Add(new EntityFactory().CreateForeignKey("key", target, []));
        return structure;
    }

    // Totals uses Table1 and Names, which uses Table4. Constant uses no table. Nobody knows what Old uses.
    // Import uses Table5 and Totals, and calls Refresh, which uses Table2. Purge uses no known table.
    // GetTotal uses Table3 and Twice, which uses no table.
    public static IDatabaseStructure CreateChainWithViewsProceduresAndFunctions()
    {
        var factory = new EntityFactory();
        var structure = CreateChain();
        var tables = structure.Schemas[0].Tables;
        var views = new[] { "Totals", "Names", "Constant", "Old" }.Select(name => factory.CreateView("dbo", name, [], null)).ToList();
        views[0].Dependencies = factory.CreateDependencies([tables[0]], [views[1]], [], []);
        views[1].Dependencies = factory.CreateDependencies([tables[3]], [], [], []);
        views[2].Dependencies = factory.CreateDependencies([], [], [], []);
        foreach (var view in views)
            structure.Schemas[0].Views.Add(view);

        var procedures = new[] { "Import", "Refresh", "Purge" }.Select(name => factory.CreateStoredProcedure("dbo", name, [], null)).ToList();
        procedures[0].Dependencies = factory.CreateDependencies([tables[4]], [views[0]], [procedures[1]], []);
        procedures[1].Dependencies = factory.CreateDependencies([tables[1]], [], [], []);
        procedures[2].Dependencies = factory.CreateDependencies([], [], [], []);
        foreach (var procedure in procedures)
            structure.Schemas[0].StoredProcedures.Add(procedure);

        var functions = new[] { "Twice", "GetTotal" }.Select(name => factory.CreateFunction("dbo", name, null)).ToList();
        functions[0].Dependencies = factory.CreateDependencies([], [], [], []);
        functions[1].Dependencies = factory.CreateDependencies([tables[2]], [], [], [functions[0]]);
        foreach (var function in functions)
            structure.Schemas[0].Functions.Add(function);
        return structure;
    }
}
