namespace ModuleProvider;

internal class ContributionManifest
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public string? Format { get; set; }
    public string? FileExtension { get; set; }
    public string? Dialect { get; set; }
    public string? Label { get; set; }
    public string? Description { get; set; }
    public IList<EntryPointManifest>? EntryPoints { get; set; }
    public bool Active { get; set; }
}
