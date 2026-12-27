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
        unreadable.ModuleInfo.FilePath = Path.Combine("Modules", "Broken", "module.json");
        var report = new ModuleLoadReport { Modules = [working, unreadable] };

        var items = new ModulesAdapter(report).GetModules();

        Assert.Equal(["Broken", "SQLite"], items.Select(item => item.Name));
        Assert.False(items[0].IsLoaded);
        Assert.Equal("Unreadable manifest.", items[0].ErrorMessage);
        Assert.Empty(items[0].Contributions);
        Assert.True(items[1].IsLoaded);
        Assert.Equal("1 of 2 loaded", items[1].ContributionSummary);
        var reader = items[1].Contributions[0];
        Assert.True(reader.IsLoaded);
        Assert.Equal("Reader", reader.Label);
        Assert.Equal("Database analysis", reader.Type);
        var unknown = items[1].Contributions[1];
        Assert.False(unknown.IsLoaded);
        Assert.Equal("Unnamed contribution", unknown.Label);
        Assert.Equal("Unknown type", unknown.Type);
        Assert.Equal("Unknown type.", unknown.ErrorMessage);
    }

    [Fact]
    public void EmptyReportShowsNoModule()
    {
        Assert.Empty(new ModulesAdapter(new ModuleLoadReport()).GetModules());
    }

    private static ModuleResult CreateModule(string name, string? errorMessage)
    {
        return new ModuleResult { ModuleInfo = new Metadata { Name = name }, ErrorMessage = errorMessage };
    }

    private static ContributionResult CreateContribution(string label, ContributionTypeEnum? type, string? errorMessage)
    {
        return new ContributionResult
        {
            ContributionInfo = new Metadata { Label = label, Type = type },
            ErrorMessage = errorMessage
        };
    }

    private class ModuleResult : IModuleLoadResult
    {
        public required IModuleInfo ModuleInfo { get; set; }
        public IList<IContributionLoadResult> Contributions { get; set; } = [];
        public string? ErrorMessage { get; set; }
    }

    private class ContributionResult : IContributionLoadResult
    {
        public required IContributionInfo ContributionInfo { get; set; }
        public object? Instance { get; set; }
        public string? ErrorMessage { get; set; }
    }

    private class Metadata : IModuleInfo, IContributionInfo
    {
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string FilePath { get; set; } = "module.json";
        public string Id { get; set; } = "";
        public ContributionTypeEnum? Type { get; set; }
        public string Label { get; set; } = "";
        public IList<InterfaceTypeEnum> SupportedInterfaceTypes { get; set; } = [];
    }
}
