namespace ModuleProvider;

internal class ContributionManifest
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public string? Label { get; set; }
    public string? Description { get; set; }
    public IList<string>? SupportedInterfaceTypes { get; set; }
    public string? Assembly { get; set; }
    public string? ClassName { get; set; }
    public bool Active { get; set; }
}
