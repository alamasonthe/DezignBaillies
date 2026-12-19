namespace DesignSystem.Colors;

public static class Palettes
{
    public static IDictionary<string, string> Light { get; set; } = new Dictionary<string, string>
    {
        ["Background"] = "#F6F8FB",
        ["Surface"] = "#FFFFFF",
        ["Border"] = "#D6DCE5",
        ["Text"] = "#1F2933",
        ["TextMuted"] = "#667085",
        ["TextInverse"] = "#667085",
        ["Accent"] = "#0288D1",
        ["Selection"] = "#D9EEF9",
        ["Danger"] = "#C62828",
        ["StatusSuccess"] = "#2E7D32",
        ["StatusWarning"] = "#ED6C02",
        ["ModalOverlay"] = "#000000"
    };

    public static IDictionary<string, string> Dark { get; set; } = new Dictionary<string, string>
    {
        ["Background"] = "#2D2D30",
        ["Surface"] = "#111827",
        ["Border"] = "#334155",
        ["Text"] = "#F8FAFC",
        ["TextMuted"] = "#CBD5E1",
        ["TextInverse"] = "#CBD5E1",
        ["Accent"] = "#38BDF8",
        ["Selection"] = "#1E3A8A",
        ["Danger"] = "#F87171",
        ["StatusSuccess"] = "#4ADE80",
        ["StatusWarning"] = "#FB923C",
        ["ModalOverlay"] = "#000000"
    };

    public static IDictionary<string, string> HighContrast { get; set; } = new Dictionary<string, string>
    {
        ["Background"] = "#FFFFFF",
        ["Surface"] = "#FFFFFF",
        ["Border"] = "#000000",
        ["Text"] = "#000000",
        ["TextMuted"] = "#000000",
        ["TextInverse"] = "#FFFFFF",
        ["Accent"] = "#0A4D8C",
        ["Selection"] = "#F9A825",
        ["Danger"] = "#C62828",
        ["StatusSuccess"] = "#2E7D32",
        ["StatusWarning"] = "#EF6C00",
        ["ModalOverlay"] = "#000000"
    };
}
