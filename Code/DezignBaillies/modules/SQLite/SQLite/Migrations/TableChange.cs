using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>What happens to an existing table.</summary>
internal class TableChange(ITable present, TableDesign after)
{
    internal ITable Present { get; set; } = present;
    internal TableDesign Before { get; set; } = new(present);
    internal TableDesign After { get; set; } = after;

    /// <summary>The columns that ALTER TABLE can add, each with the foreign key that it can bring.</summary>
    internal IList<(IColumn Column, IForeignKey? Key)> AddedColumns { get; set; } = [];

    /// <summary>ALTER TABLE is not enough: another table takes the place of this one, with the same rows.</summary>
    internal bool IsRebuilt { get; set; }
}
