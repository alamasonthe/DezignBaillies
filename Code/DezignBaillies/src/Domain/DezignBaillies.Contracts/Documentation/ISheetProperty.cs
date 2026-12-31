namespace DezignBaillies.Contracts.Documentation;

/// <summary>One characteristic of an object that only some types of databases have, for example the first number of a sequence.</summary>
public interface ISheetProperty
{
    string Name { get; set; }
    string Value { get; set; }
}
