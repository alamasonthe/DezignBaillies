using System.IO;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

public class ModulesAdapter(IModuleLoadReport report)
{
    public IList<ModuleDto> GetModules()
    {
        return report.Modules
            .Select(CreateModuleItem)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static ModuleDto CreateModuleItem(IModuleLoadResult module)
    {
        var info = module.ModuleInfo;
        var contributions = module.Contributions.Select(CreateContributionItem).ToList();
        var loadedCount = contributions.Count(item => item.Status == LoadStatusEnum.Loaded);

        return new ModuleDto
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

    private static ContributionDto CreateContributionItem(IContributionLoadResult contribution)
    {
        var info = contribution.ContributionInfo;

        return new ContributionDto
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

        return Path.GetFileName(Path.GetDirectoryName(info.FilePath)) is { Length: > 0 } folder ? folder : "Unknown module";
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
