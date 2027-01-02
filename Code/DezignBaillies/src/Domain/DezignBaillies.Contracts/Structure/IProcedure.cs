namespace DezignBaillies.Contracts.Structure;

public interface IProcedure : IRoutine
{
    IList<IRoutineParameter> Parameters { get; set; }
}
