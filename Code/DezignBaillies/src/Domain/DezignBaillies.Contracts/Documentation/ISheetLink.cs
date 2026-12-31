namespace DezignBaillies.Contracts.Documentation;

/// <summary>Another object, which has its own sheet.</summary>
public interface ISheetLink
{
    IObjectSheet Target { get; set; }

    /// <summary>What follows its name, for example "by CustomerId". It can be empty.</summary>
    string Explanation { get; set; }
}
