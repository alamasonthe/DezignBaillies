namespace DezignBaillies.Contracts.Documentation;

/// <summary>An index, a constraint or a trigger.</summary>
public interface ISheetDetail
{
    /// <summary>For example "Index".</summary>
    string Kind { get; set; }

    /// <summary>Empty when the database does not give it.</summary>
    string Name { get; set; }

    /// <summary>For example "unique, on Email".</summary>
    string Explanation { get; set; }
}
