using DezignBaillies.Contracts.Export;

namespace ExportToFile;

/// <summary>Saves one type of object in one format.</summary>
internal interface IExport<in T>
{
    ExportFormatEnum Format { get; set; }

    Task SaveAsync(T source, string path);
}
