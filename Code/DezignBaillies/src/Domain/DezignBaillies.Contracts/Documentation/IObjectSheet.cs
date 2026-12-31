namespace DezignBaillies.Contracts.Documentation;

/// <summary>What the documentation says about one object of the database. A part without content is not shown.</summary>
public interface IObjectSheet
{
    /// <summary>The name of the object. It follows the one of its schema when the database has several schemas.</summary>
    string Name { get; set; }

    /// <summary>For example "table", or "sequence" for a kind that only some types of databases have.</summary>
    string Kind { get; set; }

    /// <summary>"Field" or "Parameter".</summary>
    string FieldTitle { get; set; }

    /// <summary>The fields of a table or of a view, or the parameters of a procedure.</summary>
    IList<ISheetField> Fields { get; set; }

    /// <summary>False for a view, whose fields only have a type.</summary>
    bool HasRules { get; set; }

    /// <summary>For example "12 fields". Empty when there are none.</summary>
    string FieldCountText { get; set; }

    /// <summary>The characteristics of an object that only some types of databases have, in the order to show.</summary>
    IList<ISheetProperty> Properties { get; set; }

    /// <summary>What the analysis could not read about this object.</summary>
    IList<string> Notices { get; set; }

    /// <summary>The lists of the objects linked to this one. An empty list is absent.</summary>
    IList<ISheetLinkList> LinkLists { get; set; }

    /// <summary>The indexes, the constraints and the triggers.</summary>
    IList<ISheetDetail> TechnicalDetails { get; set; }

    /// <summary>For example "3 indexes, 1 check, 1 trigger". Empty when there are none.</summary>
    string TechnicalDetailsText { get; set; }

    /// <summary>The SQL text of the object. Empty when it has none, for example for a table, and when it cannot be read.</summary>
    string SqlText { get; set; }
}
