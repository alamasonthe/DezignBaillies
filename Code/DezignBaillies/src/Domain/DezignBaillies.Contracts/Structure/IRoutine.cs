namespace DezignBaillies.Contracts.Structure;

/// <summary>A function or a procedure.</summary>
public interface IRoutine : IDependentObject
{
    RoutineTypeEnum RoutineType { get; set; }
}
