namespace DezignBaillies.Contracts.Databases;

public enum TriggerEventEnum
{
    Insert,
    Update,
    Delete,

    /// <summary>Only PostgreSQL has it.</summary>
    Truncate
}
