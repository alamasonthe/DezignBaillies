using System.Globalization;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Display;

public class DefaultDisplayService : IDefaultDisplayService
{
    private static string FullDiagramTableLimitKey { get; set; } = "FullDiagramTableLimit";
    private static string ColumnDisplayKey { get; set; } = "ColumnDisplay";
    private static int DefaultFullDiagramTableLimit { get; set; } = 50;

    private ISettingsRepository _settings;

    public DefaultDisplayService(ISettingsRepository settings)
    {
        _settings = settings;
    }

    public async Task<bool> IsLargeAsync(IDatabaseStructure structure)
    {
        var limit = await GetNumberAsync(FullDiagramTableLimitKey) ?? DefaultFullDiagramTableLimit;
        return structure.Tables.Count > limit;
    }

    public async Task<DiagramColumnDisplayEnum> GetDefaultColumnDisplayAsync() =>
        Enum.TryParse<DiagramColumnDisplayEnum>(await _settings.GetSetting(ColumnDisplayKey), out var columns) && Enum.IsDefined(columns)
            ? columns
            : DiagramColumnDisplayEnum.All;

    private async Task<int?> GetNumberAsync(string key)
    {
        var value = await _settings.GetSetting(key);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
