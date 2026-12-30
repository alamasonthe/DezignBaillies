namespace DezignBaillies.Dtos;

/// <summary>What is saved about one panel of the page of a database.</summary>
public class PanelPreferenceDto
{
    /// <summary>First part of the names of its settings.</summary>
    public required string Name { get; set; }
    public int Width { get; set; }
    public bool IsOpen { get; set; }
}
