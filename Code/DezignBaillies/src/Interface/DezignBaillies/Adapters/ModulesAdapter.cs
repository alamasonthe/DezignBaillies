using System.IO;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

public class ModulesAdapter(IContributionCatalog catalog)
{
    public IList<ModuleDto> GetModules()
    {
        return catalog.Modules
            .Select(CreateModuleItem)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static ModuleDto CreateModuleItem(IModule module)
    {
        var contributions = module.Contributions.Select(CreateContributionItem).ToList();
        var loadedCount = contributions.Count(item => item.Status == ContributionLoadStatusEnum.Loaded);

        return new ModuleDto
        {
            Name = GetDisplayName(module),
            FilePath = module.FilePath,
            Version = module.Version,
            Author = module.Author,
            Description = module.Description,
            ErrorMessage = module.ErrorMessage ?? "",
            ContributionSummary = $"{loadedCount} of {contributions.Count} loaded",
            Status = module.Status,
            Contributions = contributions
        };
    }

    private static ContributionDto CreateContributionItem(IContribution contribution)
    {
        return new ContributionDto
        {
            Label = string.IsNullOrWhiteSpace(contribution.Label) ? "Unnamed contribution" : contribution.Label,
            Type = GetTypeName(contribution.Type),
            ErrorMessage = contribution.ErrorMessage ?? "",
            Status = contribution.Status
        };
    }

    // An unreadable manifest has no name, so the folder name identifies the module.
    private static string GetDisplayName(IModule module)
    {
        if (!string.IsNullOrWhiteSpace(module.Name))
            return module.Name;

        return Path.GetFileName(Path.GetDirectoryName(module.FilePath)) is { Length: > 0 } folder ? folder : "Unknown module";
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
