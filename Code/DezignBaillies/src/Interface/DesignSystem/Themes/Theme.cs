namespace DesignSystem.Themes;

public class Theme
{
    public required string Name { get; set; }
    public required string Label { get; set; }
    public required string IconName { get; set; }
    public required IDictionary<string, string> Colors { get; set; }
    public IDictionary<string, string> ColorAliases { get; set; } = new Dictionary<string, string>
    {
        ["StatusError"] = "Danger"
    };
    public double ModalOverlayOpacity { get; set; } = 0.35;
}
