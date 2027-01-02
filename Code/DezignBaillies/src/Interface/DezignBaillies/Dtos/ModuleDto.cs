using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Dtos;

public class ModuleDto
{
    public required string Name { get; set; }
    public required string FilePath { get; set; }
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string ErrorMessage { get; set; } = "";
    public string ContributionSummary { get; set; } = "";
    public ModuleLoadStatusEnum Status { get; set; }
    public IList<ContributionDto> Contributions { get; set; } = [];
}
