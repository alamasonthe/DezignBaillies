namespace ModuleProvider;

internal class EntryPointManifest
{
    // Null when the entry point has no user interface and fits every application.
    public string? Interface { get; set; }

    public string? Assembly { get; set; }
    public string? ClassName { get; set; }
}
