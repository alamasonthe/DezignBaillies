using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;

namespace Unit;

/// <summary>A small database for the tests.</summary>
internal class InvoiceSample
{
    private EntityFactory Factory { get; set; } = new();
    internal IDictionary<string, ITable> Tables { get; set; } = new Dictionary<string, ITable>();

    // Invoice references Customer. InvoiceLine references Invoice and Product. Customer references Country.
    // Employee references itself. Left and Right reference each other. Log has no link.
    internal IDatabaseStructure Structure { get; set; }

    internal InvoiceSample()
    {
        foreach (var name in new[] { "InvoiceLine", "Invoice", "Customer", "Country", "Product", "Employee", "Left", "Right", "Log" })
            Tables.Add(name, Factory.CreateTable("dbo", name, [Factory.CreateColumn("Id", "int", false)], null, []));
        foreach (var (source, target) in new[] { ("InvoiceLine", "Invoice"), ("InvoiceLine", "Product"), ("Invoice", "Customer"),
            ("Customer", "Country"), ("Employee", "Employee"), ("Left", "Right"), ("Right", "Left") })
        {
            Tables[source].ForeignKeys.Add(Factory.CreateForeignKey($"{source}-{target}", Tables[target],
                [(Tables[source].Columns[0], Tables[target].Columns[0])]));
        }

        Structure = Factory.CreateDatabaseStructure([
            Factory.CreateSchema(1, "dbo", [.. Tables.Values], [Factory.CreateView("dbo", "Totals", [], null)], [], []),
            Factory.CreateSchema(2, "empty", [], [], [], [])]);
    }
}
