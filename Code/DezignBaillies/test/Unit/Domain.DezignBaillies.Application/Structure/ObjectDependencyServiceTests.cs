using DezignBaillies.Application;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ObjectDependencyServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private InvoiceSample Sample { get; set; } = new();
    private IDictionary<string, ITable> Tables => Sample.Tables;

    [Fact]
    public void TablesOfAViewAreFoundThroughTheOtherViews()
    {
        IView Create(string name, string[] tables, params IView[] views)
        {
            var view = Factory.CreateView("dbo", name, [], null);
            view.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, [], []);
            return view;
        }
        string? Find(IView view) => CreateService().FindTables(view) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var customers = Create("Customers", ["Customer", "Country"]);
        var invoices = Create("Invoices", ["Invoice", "Customer"], customers);
        var sales = Create("Sales", ["Invoice", "Product"], invoices, customers);
        Assert.Equal("Customer Country", Find(customers));
        Assert.Equal("Invoice Product Customer Country", Find(sales));
        Assert.Equal("", Find(Create("Constant", [])));

        // Views that use each other, and a view that uses itself.
        customers.Dependencies!.Views.Add(sales);
        sales.Dependencies!.Views.Add(sales);
        Assert.Equal("Customer Country Invoice Product", Find(customers));

        // An incomplete list would be misleading.
        customers.Dependencies.Views.Add(Factory.CreateView("dbo", "Unknown", [], null));
        Assert.Null(Find(sales));
    }

    [Fact]
    public void TablesOfAProcedureAreFoundThroughItsViewsAndTheProceduresItCalls()
    {
        IStoredProcedure Create(string name, string[] tables, IList<IView> views, params IStoredProcedure[] procedures)
        {
            var procedure = Factory.CreateStoredProcedure("dbo", name, [], null);
            procedure.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, procedures, []);
            return procedure;
        }
        string? Find(IStoredProcedure procedure) =>
            CreateService().FindTables(procedure) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"], Tables["Country"]], [], [], []);
        var addLog = Create("AddLog", ["Log"], []);
        var addInvoice = Create("AddInvoice", ["Invoice"], [customers], addLog);
        var import = Create("Import", [], [], addInvoice);
        Assert.Equal("Invoice Customer Country Log", Find(addInvoice));
        Assert.Equal("Invoice Customer Country Log", Find(import));

        // A procedure that calls its caller, and one that calls itself.
        addLog.Dependencies!.StoredProcedures.Add(import);
        addLog.Dependencies.StoredProcedures.Add(addLog);
        Assert.Equal("Log Invoice Customer Country", Find(addLog));

        addLog.Dependencies.StoredProcedures.Add(Factory.CreateStoredProcedure("dbo", "Unknown", [], null));
        Assert.Null(Find(import));
    }

    [Fact]
    public void UsersOfATableAreFoundByTheShortestWay()
    {
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", [], [], [], [])]);
        var schema = structure.Schemas[0];
        string? Find(string table) => CreateService().FindUsers(structure).TryGetValue(Tables[table], out var users)
            ? string.Join(", ", users.Select(user => user.Through is null ? user.Source.Name : $"{user.Source.Name} through {user.Through.Name}"))
            : null;

        var getCountry = Factory.CreateFunction("dbo", "GetCountry", null);
        getCountry.Dependencies = Factory.CreateDependencies([Tables["Country"]], [], [], []);
        schema.Functions.Add(getCountry);
        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [], [], [getCountry]);
        schema.Views.Add(customers);
        var import = Factory.CreateStoredProcedure("dbo", "Import", [], null);
        import.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [customers], [], []);
        schema.StoredProcedures.Add(import);

        // A direct use wins over a use through another object, which is the one named by the source.
        Assert.Equal("Customers, Import", Find("Customer"));
        Assert.Equal("Customers through GetCountry, Import through Customers, GetCountry", Find("Country"));
        Assert.Null(Find("Product"));

        // The shortest way is kept, even when it is found in the last list.
        import.Dependencies.Functions.Add(getCountry);
        Assert.Equal("Customers through GetCountry, Import through GetCountry, GetCountry", Find("Country"));

        // Objects that use each other, then an object whose tables are not known.
        getCountry.Dependencies.Views.Add(customers);
        Assert.Equal("Customers, Import, GetCountry through Customers", Find("Customer"));
        var old = Factory.CreateView("dbo", "Old", [], null);
        schema.Views.Add(old);
        customers.Dependencies.Views.Add(old);
        Assert.Equal("Customers, Import, GetCountry through Customers", Find("Customer"));
    }

    [Fact]
    public void TablesAreFoundThroughTheFunctions()
    {
        IFunction Create(string name, string[] tables, IList<IView> views, params IFunction[] functions)
        {
            var function = Factory.CreateFunction("dbo", name, null);
            function.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, [], functions);
            return function;
        }
        string? Find(IDependentObject source) =>
            CreateService().FindTables(source) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var getCountry = Create("GetCountry", ["Country"], []);
        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [], [], [getCountry]);
        var getInvoices = Create("GetInvoices", ["Invoice"], [customers]);
        var import = Factory.CreateStoredProcedure("dbo", "Import", [], null);
        import.Dependencies = Factory.CreateDependencies([Tables["Log"]], [], [], [getInvoices]);
        Assert.Equal("Customer Country", Find(customers));
        Assert.Equal("Invoice Customer Country", Find(getInvoices));
        Assert.Equal("Log Invoice Customer Country", Find(import));
        Assert.Equal("", Find(Create("Twice", [], [])));

        // A function that uses its caller, and one that uses itself.
        getCountry.Dependencies!.Functions.Add(getInvoices);
        getCountry.Dependencies.Functions.Add(getCountry);
        Assert.Equal("Country Invoice Customer", Find(getCountry));

        getCountry.Dependencies.Functions.Add(Factory.CreateFunction("dbo", "Unknown", null));
        Assert.Null(Find(import));
    }

    private static ObjectDependencyService CreateService() => new();
}
