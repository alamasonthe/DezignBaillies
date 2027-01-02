namespace DezignBaillies.Contracts.Structure;

public interface IColumn : ISpecificDetails
{
    public string Name { get; set; }
    public string DataType { get; set; }
    public bool IsNullable { get; set; }

    /// <summary>Value of a new row when none is given, without the parentheses around it, or null without default.</summary>
    public string? ColumnDefault { get; set; }

    public bool IsGenerated { get; set; }

    /// <summary>Expression of a generated column, without the parentheses around it, or null when the database does not give it.</summary>
    public string? GenerationExpression { get; set; }

    /// <summary>The database numbers the new rows: IDENTITY, serial or AUTOINCREMENT.</summary>
    public bool IsAutoIncrement { get; set; }
}
