namespace PersistenceSqlite.Dtos;

public class FunctionDto
{
    public int Id { get; set; }
    public int DatabaseId { get; set; }
    public int Position { get; set; }
    public string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? Definition { get; set; }

    // Distinguishes a function that uses nothing from a function whose dependencies were not read.
    public bool AreDependenciesKnown { get; set; }
    public string? DependenciesError { get; set; }
    public IList<FunctionDependencyDto> Dependencies { get; set; } = [];
}
