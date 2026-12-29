namespace PersistenceSqlite.Dtos;

// Exactly one reference is present.
public abstract class DependencyDto
{
    public int Id { get; set; }
    public int Position { get; set; }
    public int? ReferencedTableId { get; set; }
    public TableDto? ReferencedTable { get; set; }

    // Names in the referenced table. Null when the list is not complete.
    public IList<string>? UsedColumns { get; set; }

    // False for the analyses made before the columns were read.
    public bool AreColumnsSearched { get; set; }
    public int? ReferencedViewId { get; set; }
    public ViewDto? ReferencedView { get; set; }
    public int? ReferencedFunctionId { get; set; }
    public FunctionDto? ReferencedFunction { get; set; }
}
