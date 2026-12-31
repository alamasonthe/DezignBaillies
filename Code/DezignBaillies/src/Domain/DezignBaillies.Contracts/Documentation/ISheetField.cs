namespace DezignBaillies.Contracts.Documentation;

/// <summary>A field, or a parameter of a procedure.</summary>
public interface ISheetField
{
    string Name { get; set; }
    string DataType { get; set; }

    /// <summary>What it accepts, in a few words, for example "Link, required".</summary>
    string Rules { get; set; }

    /// <summary>The field belongs to the primary key or to a link.</summary>
    bool IsKey { get; set; }
}
