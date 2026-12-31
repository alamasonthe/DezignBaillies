namespace DezignBaillies.Dtos;

/// <summary>Another object, whose sheet opens with a click.</summary>
public class DocumentedLinkDto
{
    public required DocumentedObjectDto Target { get; set; }

    /// <summary>For example "by CustomerId". It can be empty.</summary>
    public string Explanation { get; set; } = "";
}
