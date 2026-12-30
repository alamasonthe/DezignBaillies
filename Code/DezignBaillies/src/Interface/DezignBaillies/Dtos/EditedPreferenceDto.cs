namespace DezignBaillies.Dtos;

public sealed class EditedPreferenceDto
{
    public required string Key { get; set; }
    public string Value { get; set; } = string.Empty;
    public string InitialValue { get; set; } = string.Empty;
}
