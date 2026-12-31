namespace DezignBaillies.Dtos;

/// <summary>An index, a constraint or a trigger.</summary>
public class TechnicalDetailDto
{
    /// <summary>For example "Index".</summary>
    public required string Category { get; set; }

    /// <summary>Empty when the database does not give it.</summary>
    public string Name { get; set; } = "";

    /// <summary>For example "unique, on Email".</summary>
    public string Explanation { get; set; } = "";
}
