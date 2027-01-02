namespace DezignBaillies.Contracts.Structure;

/// <summary>A trigger of a table or of a view.</summary>
public interface ITrigger : ISpecificDetails
{
    string Name { get; set; }

    /// <summary>Null when it is not known.</summary>
    TriggerActionTimingEnum? ActionTiming { get; set; }

    /// <summary>What starts the trigger, among what all the types of databases have. Empty when nothing of it does, or when it is not known.</summary>
    IList<TriggerEventEnum> Events { get; set; }
    bool IsEnabled { get; set; }

    /// <summary>SQL text, or null when it cannot be read. In PostgreSQL, the body is in the function that this text names.</summary>
    string? Definition { get; set; }
}
