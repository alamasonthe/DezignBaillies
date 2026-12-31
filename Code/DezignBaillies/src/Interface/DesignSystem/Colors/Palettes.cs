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
        ["ControlBorder"] = "#667085",
        ["Hover"] = "#C0D9EEF9",
        ["AccentText"] = "#FFFFFF",
        ["LinkText"] = "#0B4FB3",
        ["Favorite"] = "#ED6C02",
        ["ModalOverlay"] = "#000000",
        ["CodeKeyword"] = "#0B4FB3",
        ["CodeType"] = "#6B2FA0",
        ["CodeText"] = "#9A3412",
        ["CodeComment"] = "#2F6B34",
        ["CodeNumber"] = "#0A6470",
        ["CodeVariable"] = "#9D174D"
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
        ["ControlBorder"] = "#64748B",
        ["Hover"] = "#801E3A8A",
        ["AccentText"] = "#0B1220",
        ["LinkText"] = "#7DD3FC",
        ["Favorite"] = "#FBBF24",
        ["ModalOverlay"] = "#000000",
        ["CodeKeyword"] = "#93C5FD",
        ["CodeType"] = "#D8B4FE",
        ["CodeText"] = "#FDBA74",
        ["CodeComment"] = "#9BD69B",
        ["CodeNumber"] = "#7DE0E8",
        ["CodeVariable"] = "#F9A8D4"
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
        ["ControlBorder"] = "#000000",
        ["Hover"] = "#80F9A825",
        ["AccentText"] = "#FFFFFF",
        ["LinkText"] = "#0A4D8C",
        ["Favorite"] = "#000000",
        ["ModalOverlay"] = "#000000",
        ["CodeKeyword"] = "#00308F",
        ["CodeType"] = "#4A0072",
        ["CodeText"] = "#6B1500",
        ["CodeComment"] = "#0B3D0B",
        ["CodeNumber"] = "#003840",
        ["CodeVariable"] = "#6A0036"
    };
}
