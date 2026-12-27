namespace DezignBaillies.Adapters;

public class ModuleItemAdapter
{
    public required string Name { get; set; }
    public required string FilePath { get; set; }
    public string Type { get; set; } = "Unknown";
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsLoaded { get; set; }
}
