using System.Text.Json;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

public class FileModuleProvider(string rootPath, IInterfaceContext interfaceContext,
    Func<Type, object> createInstance) : IModuleProvider
{
    private JsonSerializerOptions _jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<IList<IModuleLoadResult>> LoadModulesAsync()
    {
        var modules = new List<IModuleLoadResult>();
        foreach (var path in FindManifests())
            modules.Add(await LoadModuleAsync(path));

        return modules;
    }

    private IList<string> FindManifests()
    {
        if (!Directory.Exists(rootPath))
            return [];

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        return Directory.EnumerateFiles(rootPath, "module.json", options)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<IModuleLoadResult> LoadModuleAsync(string manifestPath)
    {
        var info = new Module { FilePath = manifestPath };
        var module = new ModuleLoadResult { Module = info };

        try
        {
            var manifest = await ReadManifestAsync(manifestPath);
            info.Name = manifest.Name ?? string.Empty;
            info.Version = manifest.Version ?? string.Empty;
            info.Author = manifest.Author ?? string.Empty;
            info.Description = manifest.Description ?? string.Empty;

            var directory = Path.GetDirectoryName(manifestPath)!;
            var context = new AssemblyContextLoader();
            foreach (var contribution in manifest.Contributions!.Where(item => item.Active))
                module.Contributions.Add(LoadContribution(contribution, directory, context));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            module.Status = ModuleLoadStatusEnum.NotLoaded;
            module.ErrorMessage = $"The module manifest could not be read: {error.Message}";
        }

        return module;
    }

    private async Task<ModuleManifest> ReadManifestAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        var manifest = await JsonSerializer.DeserializeAsync<ModuleManifest>(stream, _jsonOptions);

        if (manifest?.Contributions is null || manifest.Contributions.Any(item => item is null))
            throw new JsonException("The list of contributions is missing or incomplete.");

        return manifest;
    }

    private IContributionLoadResult LoadContribution(
        ContributionManifest manifest, string directory, AssemblyContextLoader context)
    {
        var info = new Contribution
        {
            Id = manifest.Id ?? string.Empty,
            DiagramFormat = manifest.Format,
            FileExtension = manifest.FileExtension,
            SqlDialect = manifest.Dialect,
            Label = manifest.Label ?? string.Empty,
            Description = manifest.Description ?? string.Empty
        };
        var contribution = new ContributionLoadResult { Contribution = info };

        // A module is external code: any failure must stay limited to its own contribution.
        try
        {
            info.Type = ParseName<ContributionTypeEnum>(manifest.Type, "contribution type");

            var contributionClass = SelectContributionClass(manifest.ContributionClasses);
            if (contributionClass is null)
                contribution.Status = ContributionLoadStatusEnum.NotCompatible;
            else
                contribution.Instance = createInstance(FindImplementation(contributionClass, directory, context));
        }
        catch (Exception error)
        {
            contribution.Status = ContributionLoadStatusEnum.NotLoaded;
            contribution.ErrorMessage = error.Message;
        }

        return contribution;
    }

    private ContributionClass? SelectContributionClass(IList<ContributionClass>? contributionClasses)
    {
        if (contributionClasses is null || contributionClasses.Count == 0 || contributionClasses.Any(item => item is null))
            throw new InvalidDataException("The list of entry points is missing or incomplete.");

        foreach (var item in contributionClasses.Where(item => item.Interface is not null))
            ParseName<InterfaceTypeEnum>(item.Interface, "interface type");

        if (contributionClasses.DistinctBy(item => item.Interface).Count() != contributionClasses.Count)
            throw new InvalidDataException("Several entry points use the same interface type.");

        var current = interfaceContext.InterfaceType.ToString();
        return contributionClasses.FirstOrDefault(item => item.Interface == current)
            ?? contributionClasses.FirstOrDefault(item => item.Interface is null);
    }

    private static T ParseName<T>(string? name, string description) where T : struct, Enum
    {
        // Enum.TryParse would also accept numbers.
        if (name is null || !Enum.GetNames<T>().Contains(name))
            throw new InvalidDataException($"Unknown {description} '{name}'.");

        return Enum.Parse<T>(name);
    }

    private static Type FindImplementation(
        ContributionClass contributionClass, string directory, AssemblyContextLoader context)
    {
        var fileName = contributionClass.Assembly;
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
            throw new InvalidDataException($"Invalid assembly name '{fileName}'.");

        var path = Path.Combine(directory, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Assembly '{fileName}' was not found.");

        if (string.IsNullOrWhiteSpace(contributionClass.ClassName))
            throw new InvalidDataException("The class name is missing.");

        return context.LoadModuleAssembly(path).GetType(contributionClass.ClassName)
            ?? throw new InvalidDataException($"Class '{contributionClass.ClassName}' was not found in '{fileName}'.");
    }
}
