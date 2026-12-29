using System.IO;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Adapters;

public class ModulesAdapter(IModuleLoadReport report)
{
    public IList<ModuleItemAdapter> GetModules()
    {
        return report.Modules
            .Select(CreateModuleItem)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static ModuleItemAdapter CreateModuleItem(IModuleLoadResult module)
    {
        var info = module.ModuleInfo;
        var contributions = module.Contributions.Select(CreateContributionItem).ToList();
        var loadedCount = contributions.Count(item => item.Status == LoadStatusEnum.Loaded);

        return new ModuleItemAdapter
        {
            Name = GetDisplayName(info),
            FilePath = info.FilePath,
            Version = info.Version,
            Author = info.Author,
            Description = info.Description,
            ErrorMessage = module.ErrorMessage ?? "",
            ContributionSummary = $"{loadedCount} of {contributions.Count} loaded",
            Status = module.Status,
            Contributions = contributions
        };
    }

    private static ContributionItemAdapter CreateContributionItem(IContributionLoadResult contribution)
    {
        var info = contribution.ContributionInfo;

        return new ContributionItemAdapter
        {
            Label = string.IsNullOrWhiteSpace(info.Label) ? "Unnamed contribution" : info.Label,
            Type = GetTypeName(info.Type),
            ErrorMessage = contribution.ErrorMessage ?? "",
            Status = contribution.Status
        };
    }

    // An unreadable manifest has no name, so the folder name identifies the module.
    private static string GetDisplayName(IModuleInfo info)
    {
        if (!string.IsNullOrWhiteSpace(info.Name))
            return info.Name;

        return Directory.GetParent(info.FilePath)?.Name ?? "Unknown module";
    }

    private static string GetTypeName(ContributionTypeEnum? type)
    {
        return type switch
        {
            ContributionTypeEnum.DatabaseAnalysis => "Database analysis",
            ContributionTypeEnum.DiagramGeneration => "Diagram generation",
            ContributionTypeEnum.DiagramVisualization => "Diagram visualization",
            ContributionTypeEnum.SqlSyntax => "SQL syntax",
            _ => "Unknown type"
        };
    }
}
