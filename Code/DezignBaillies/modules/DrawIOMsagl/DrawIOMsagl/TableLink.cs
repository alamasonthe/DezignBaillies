using DezignBaillies.Contracts.Structure;

namespace DrawIOMsagl;

/// <summary>Line of a foreign key. A key with several columns has one line, on its first column pair.</summary>
internal class TableLink
{
    internal required TableBox Source { get; set; }
    internal required TableBox Target { get; set; }
    internal IColumn? ReferencingColumn { get; set; }
    internal IColumn? TargetColumn { get; set; }
    internal bool LeavesFromRight { get; set; }
    internal bool ArrivesOnRight { get; set; }

    /// <summary>Places of the ends on the titles, when the columns have no row.</summary>
    internal double SourceTitleShare { get; set; } = 0.5;
    internal double TargetTitleShare { get; set; } = 0.5;

    internal double SourceY => Source.Y + Source.GetEndHeight(ReferencingColumn, SourceTitleShare);
    internal double TargetY => Target.Y + Target.GetEndHeight(TargetColumn, TargetTitleShare);

    /// <summary>Bends of the line, from the source to the target.</summary>
    internal IList<(double X, double Y)> Bends { get; set; } = [];
}
