namespace DezignBaillies.Contracts.Structure;

public interface IStoredProcedure : IDependentObject
{
    IList<IProcedureParameter> Parameters { get; set; }
}
