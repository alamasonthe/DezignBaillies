namespace DezignBaillies.Contracts.Databases;

public interface IStoredProcedure : IDependentObject
{
    IList<IProcedureParameter> Parameters { get; set; }
}
