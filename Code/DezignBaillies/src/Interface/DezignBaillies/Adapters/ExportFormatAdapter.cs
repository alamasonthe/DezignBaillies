using DezignBaillies.Contracts.Export;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

public static class ExportFormatAdapter
{
    /// <summary>The menu shows the formats in this order.</summary>
    public static IList<ExportFormatDto> CreateDtos() =>
    [
        new() { Format = ExportFormatEnum.Html, Name = "HTML", FileExtension = "html" },
        new() { Format = ExportFormatEnum.Markdown, Name = "Markdown", FileExtension = "md", HasSeveralFiles = true }
    ];
}
