using DezignBaillies.Contracts.Databases;

namespace DrawIOMsagl;

/// <summary>Line of a foreign key. A key with several columns has one line, on its first column pair.</summary>
internal class TableLink
{
    internal required TableBox Source { get; set; }
    internal required TableBox Target { get; set; }
    internal IColumn? SourceColumn { get; set; }
    internal IColumn? TargetColumn { get; set; }
    internal bool LeavesFromRight { get; set; }
    internal bool ArrivesOnRight { get; set; }

    internal double SourceY => Source.Y + Source.GetRowCenter(SourceColumn);
    internal double TargetY => Target.Y + Target.GetRowCenter(TargetColumn);

    /// <summary>Bends of the line, from the source to the target.</summary>
    internal IList<(double X, double Y)> Bends { get; set; } = [];
}
