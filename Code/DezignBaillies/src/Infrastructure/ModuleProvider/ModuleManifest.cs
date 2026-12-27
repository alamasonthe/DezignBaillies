namespace ModuleProvider;

// Content of module.json. Values stay as text so that one invalid contribution does not reject the whole file.
internal class ModuleManifest
{
    public string? Name { get; set; }
    public string? Version { get; set; }
    public string? Author { get; set; }
    public string? Description { get; set; }
    public IList<ContributionManifest>? Contributions { get; set; }
}
