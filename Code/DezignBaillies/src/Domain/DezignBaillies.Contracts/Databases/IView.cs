namespace DezignBaillies.Contracts.Databases;

public interface IView : IDependentObject
{
    /// <summary>Empty when the database cannot evaluate the view.</summary>
    IList<IColumn> Columns { get; set; }
}
