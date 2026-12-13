namespace DezignBaillies.DialogHost.Pages.Settings;

internal sealed class Setting
{
    public required string Key { get; set; }
    public string DefaultValue { get; set; } = string.Empty;
    public string InitialValue { get; set; } = string.Empty;
    public required Func<string> ReadValue { get; set; }
    public required Action<string> WriteValue { get; set; }
    public Func<string, bool>? Validate { get; set; }
    public Action<string>? Apply { get; set; }
}
