namespace DezignBaillies.Contracts.Structure;

public interface IProcedure : IDependentObject
{
    IList<IRoutineParameter> Parameters { get; set; }
}
