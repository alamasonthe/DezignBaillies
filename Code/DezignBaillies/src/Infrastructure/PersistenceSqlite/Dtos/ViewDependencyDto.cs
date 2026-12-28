namespace PersistenceSqlite.Dtos;

// Exactly one of the two references is present.
public class ViewDependencyDto
{
    public int Id { get; set; }
    public int ViewId { get; set; }
    public int Position { get; set; }
    public int? ReferencedTableId { get; set; }
    public TableDto? ReferencedTable { get; set; }
    public int? ReferencedViewId { get; set; }
    public ViewDto? ReferencedView { get; set; }
}
