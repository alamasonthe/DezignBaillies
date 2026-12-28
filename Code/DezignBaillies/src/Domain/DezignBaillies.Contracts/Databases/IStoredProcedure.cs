namespace DezignBaillies.Contracts.Databases;

public interface IStoredProcedure
{
    public string SchemaName { get; set; }
    public string Name { get; set; }
    public IList<IProcedureParameter> Parameters { get; set; }

    /// <summary>SQL text of the procedure, or null when it cannot be read.</summary>
    public string? Definition { get; set; }
}
