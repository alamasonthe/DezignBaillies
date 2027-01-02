using System.IO;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ModulesAdapterTests
{
    [Fact]
    public void ReportShowsTheStateOfModulesAndContributions()
    {
        var working = CreateModule("SQLite", null);
        working.Contributions.Add(CreateContribution("Reader", ContributionTypeEnum.DatabaseAnalysis, null));
        working.Contributions.Add(CreateContribution("", null, "Unknown type."));
        var unreadable = CreateModule("", "Unreadable manifest.");
        unreadable.Module.FilePath = Path.Combine("Modules", "Broken", "module.json");
        var report = new ModuleLoadReport { Modules = [working, unreadable] };

        var items = new ModulesAdapter(report).GetModules();

        Assert.Equal(["Broken", "SQLite"], items.Select(item => item.Name));
        Assert.Equal(ModuleLoadStatusEnum.NotLoaded, items[0].Status);
        Assert.Equal("Unreadable manifest.", items[0].ErrorMessage);
        Assert.Empty(items[0].Contributions);
        Assert.Equal(ModuleLoadStatusEnum.Loaded, items[1].Status);
        Assert.Equal("1 of 2 loaded", items[1].ContributionSummary);
        var reader = items[1].Contributions[0];
        Assert.Equal(ContributionLoadStatusEnum.Loaded, reader.Status);
        Assert.Equal("Reader", reader.Label);
        Assert.Equal("Database analysis", reader.Type);
        var unknown = items[1].Contributions[1];
        Assert.Equal(ContributionLoadStatusEnum.NotLoaded, unknown.Status);
        Assert.Equal("Unnamed contribution", unknown.Label);
        Assert.Equal("Unknown type", unknown.Type);
        Assert.Equal("Unknown type.", unknown.ErrorMessage);
    }

    [Fact]
    public void IncompatibleItemsAreNotShownAsErrors()
    {
        var module = CreateModule("Web only", null);
        module.Status = ModuleLoadStatusEnum.NotCompatible;
        var contribution = CreateContribution("Viewer", ContributionTypeEnum.DiagramVisualization, null);
        contribution.Status = ContributionLoadStatusEnum.NotCompatible;
        module.Contributions.Add(contribution);

        var item = Assert.Single(new ModulesAdapter(new ModuleLoadReport { Modules = [module] }).GetModules());

        Assert.Equal(ModuleLoadStatusEnum.NotCompatible, item.Status);
        Assert.Empty(item.ErrorMessage);
        Assert.Equal("0 of 1 loaded", item.ContributionSummary);
        Assert.Equal(ContributionLoadStatusEnum.NotCompatible, Assert.Single(item.Contributions).Status);
    }

    [Fact]
    public void EmptyReportShowsNoModule()
    {
        Assert.Empty(new ModulesAdapter(new ModuleLoadReport()).GetModules());
    }

    private static ModuleResult CreateModule(string name, string? errorMessage)
    {
        return new ModuleResult { Module = new Metadata { Name = name }, ErrorMessage = errorMessage, Status = errorMessage is null ? ModuleLoadStatusEnum.Loaded : ModuleLoadStatusEnum.NotLoaded };
    }

    private static ContributionResult CreateContribution(string label, ContributionTypeEnum? type, string? errorMessage)
    {
        return new ContributionResult
        {
            Contribution = new Metadata { Label = label, Type = type },
            ErrorMessage = errorMessage,
            Status = GetStatus(errorMessage)
        };
    }

    private static ContributionLoadStatusEnum GetStatus(string? errorMessage) =>
        errorMessage is null ? ContributionLoadStatusEnum.Loaded : ContributionLoadStatusEnum.NotLoaded;

    private class ModuleResult : IModuleLoadResult
    {
        public required IModule Module { get; set; }
        public IList<IContributionLoadResult> Contributions { get; set; } = [];
        public ModuleLoadStatusEnum Status { get; set; }
        public string? ErrorMessage { get; set; }
    }

    private class ContributionResult : IContributionLoadResult
    {
        public required IContribution Contribution { get; set; }
        public object? Instance { get; set; }
        public ContributionLoadStatusEnum Status { get; set; }
        public string? ErrorMessage { get; set; }
    }

    private class Metadata : IModule, IContribution
    {
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string FilePath { get; set; } = "module.json";
        public string? DiagramFormat { get; set; }
        public string? FileExtension { get; set; }
        public string? SqlDialect { get; set; }
        public string Id { get; set; } = "";
        public ContributionTypeEnum? Type { get; set; }
        public string Label { get; set; } = "";
    }
}
