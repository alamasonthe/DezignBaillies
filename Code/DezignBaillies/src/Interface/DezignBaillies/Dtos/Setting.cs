namespace DezignBaillies.Dtos;

public sealed class Setting
{
    public required string Key { get; set; }
    public string Value { get; set; } = string.Empty;
    public string InitialValue { get; set; } = string.Empty;
}
