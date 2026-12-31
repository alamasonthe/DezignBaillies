namespace DezignBaillies.Dtos;

/// <summary>A column of a table or of a view, or a parameter of a procedure.</summary>
public class DocumentedColumnDto
{
    public required string Name { get; set; }
    public required string DataType { get; set; }

    /// <summary>For example "Link, required".</summary>
    public string Rules { get; set; } = "";

    /// <summary>The column belongs to the primary key or to a link.</summary>
    public bool IsKey { get; set; }
}
