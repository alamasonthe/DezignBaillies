namespace DezignBaillies.Contracts.Databases;

public interface IView : IDependentObject
{
    /// <summary>Empty when the database cannot evaluate the view.</summary>
    IList<IColumn> Columns { get; set; }

    /// <summary>Only for the views whose rows are stored.</summary>
    IList<IIndex> Indexes { get; set; }
    IList<ITrigger> Triggers { get; set; }
}
