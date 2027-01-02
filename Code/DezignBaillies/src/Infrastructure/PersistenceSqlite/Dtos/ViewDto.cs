namespace PersistenceSqlite.Dtos;

public class ViewDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }
    public IList<ViewColumnDto> Columns { get; set; } = [];
    public IList<IndexDto> Indexes { get; set; } = [];
    public IList<TriggerDto> Triggers { get; set; } = [];

    // Distinguishes a view that uses nothing from a view whose dependencies were not read.
    public bool AreDependenciesKnown { get; set; }
    public string? DependenciesError { get; set; }
    public IList<ViewDependencyDto> Dependencies { get; set; } = [];
}
