namespace DezignBaillies.Contracts.Contributions;

/// <summary>Choices of the user that apply to any diagram format. A generator ignores the ones it cannot respect.</summary>
public interface IDiagramOptions
{
    DiagramLayoutEnum Layout { get; set; }
    bool ShowTypes { get; set; }
}
