namespace PersistenceSqlite.Dtos;

public class SpecificDatabaseObjectPropertyDto
{
    public required string Name { get; set; }
    public string? Value { get; set; }
    public bool IsReadable { get; set; }
    public bool IsSql { get; set; }
    public bool IsMinor { get; set; }
    public bool ReplacesName { get; set; }
}
