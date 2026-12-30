namespace DezignBaillies.Contracts.Structure;

public enum TriggerEventEnum
{
    Insert,
    Update,
    Delete,

    /// <summary>Only PostgreSQL has it.</summary>
    Truncate
}
