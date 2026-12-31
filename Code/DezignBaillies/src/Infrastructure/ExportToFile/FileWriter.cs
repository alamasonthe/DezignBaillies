namespace ExportToFile;

/// <summary>Writes the content of any export in a file.</summary>
internal static class FileWriter
{
    /// <summary>Creates the folder when it is missing. When the writing fails, an existing file stays unchanged.</summary>
    internal static async Task SaveAsync(Stream content, string path)
    {
        if (Directory.Exists(path))
            throw new IOException($"\"{path}\" is a folder, not a file.");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        // The existing file is replaced only once the new one is complete.
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = File.Create(temporaryPath))
                await content.CopyToAsync(file);
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
