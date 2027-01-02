namespace DezignBaillies.Dtos;

/// <summary>The sheet of one object of the database. A part without content is hidden.</summary>
public class DocumentedObjectDto
{
    public required string Name { get; set; }

    /// <summary>For example "table".</summary>
    public required string DatabaseObjectType { get; set; }

    /// <summary>"Column" or "Parameter".</summary>
    public string ColumnTitle { get; set; } = "Column";

    public IList<DocumentedColumnDto> Columns { get; set; } = [];

    /// <summary>False for a view, whose columns only have a type.</summary>
    public bool HasRules { get; set; }

    /// <summary>For example "12 columns". Empty when there are none.</summary>
    public string ColumnCountText { get; set; } = "";

    /// <summary>The name of each characteristic, then its value.</summary>
    public IList<KeyValuePair<string, string>> Properties { get; set; } = [];

    /// <summary>What the analysis could not read about this object.</summary>
    public IList<string> Notices { get; set; } = [];

    /// <summary>The title of each list, then its links.</summary>
    public IList<KeyValuePair<string, IList<DocumentedLinkDto>>> LinkLists { get; set; } = [];

    public IList<TechnicalDetailDto> TechnicalDetails { get; set; } = [];

    /// <summary>For example "3 indexes, 1 check, 1 trigger". Empty when there are none.</summary>
    public string TechnicalDetailsText { get; set; } = "";

    public string SqlText { get; set; } = "";
}
