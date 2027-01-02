using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService
{
    private IModuleProvider _moduleProvider;
    private IContributionCatalog _catalog;
    private ILogger _logger;

    public CatalogService(IModuleProvider moduleProvider, IContributionCatalog catalog, ILogger logger)
    {
        _moduleProvider = moduleProvider;
        _catalog = catalog;
        _logger = logger;
    }

    public async Task BuildAsync()
    {
        try
        {
            foreach (var module in await _moduleProvider.LoadModulesAsync())
            {
                RegisterModule(module);
                LogErrors(module);
                _catalog.Modules.Add(module);
            }
        }
        catch (Exception error)
        {
            // The application must start even when the modules cannot be read.
            _logger.Log(LogLevelEnum.Error, $"The modules could not be loaded: {error.Message}");
        }
    }

    private void RegisterModule(IModule module)
    {
        if (module.Status != ModuleLoadStatusEnum.Loaded)
            return;

        if (!IsComplete(module))
        {
            module.Status = ModuleLoadStatusEnum.NotLoaded;
            module.ErrorMessage = "The module name or version is missing.";
            foreach (var contribution in module.Contributions)
                Reject(contribution, "The module was rejected.");
            return;
        }

        foreach (var contribution in module.Contributions)
            RegisterContribution(module, contribution);

        SetModuleStatus(module);
    }

    private static void SetModuleStatus(IModule module)
    {
        var statuses = module.Contributions.Select(contribution => contribution.Status).ToList();
        if (statuses.Contains(ContributionLoadStatusEnum.Loaded))
            return;

        if (statuses.Count > 0 && statuses.All(status => status == ContributionLoadStatusEnum.NotCompatible))
        {
            module.Status = ModuleLoadStatusEnum.NotCompatible;
            return;
        }

        module.Status = ModuleLoadStatusEnum.NotLoaded;
        module.ErrorMessage = "The module has no working contribution.";
    }

    private void RegisterContribution(IModule module, IContribution contribution)
    {
        if (contribution.Status != ContributionLoadStatusEnum.Loaded)
            return;

        if (!IsComplete(contribution))
        {
            Reject(contribution, "The contribution id, label or description is missing.");
            return;
        }

        if (IsRegistered(contribution.Id))
        {
            Reject(contribution, $"The contribution id '{contribution.Id}' is already used.");
            return;
        }

        if (contribution.Type is ContributionTypeEnum.DiagramGeneration or ContributionTypeEnum.DiagramVisualization
            && string.IsNullOrWhiteSpace(contribution.DiagramFormat))
        {
            Reject(contribution, "The diagram format is missing.");
            return;
        }

        if (contribution.Type == ContributionTypeEnum.DiagramGeneration && !IsFileExtension(contribution.FileExtension))
        {
            Reject(contribution, "The file extension is missing or contains other characters than letters and digits.");
            return;
        }

        if (contribution.Type == ContributionTypeEnum.SqlSyntax && string.IsNullOrWhiteSpace(contribution.SqlDialect))
        {
            Reject(contribution, "The SQL dialect is missing.");
            return;
        }

        switch (contribution.Type)
        {
            case ContributionTypeEnum.DatabaseAnalysis:
                AddToCatalog(_catalog.DatabaseAnalyses, module, contribution);
                break;
            case ContributionTypeEnum.DiagramGeneration:
                AddToCatalog(_catalog.DiagramGenerators, module, contribution);
                break;
            case ContributionTypeEnum.DiagramVisualization:
                AddToCatalog(_catalog.DiagramViewers, module, contribution);
                break;
            case ContributionTypeEnum.SqlSyntax:
                AddToCatalog(_catalog.SqlSyntaxes, module, contribution);
                break;
            case ContributionTypeEnum.SqlExecution:
                AddToCatalog(_catalog.SqlExecutions, module, contribution);
                break;
            default:
                Reject(contribution, "The contribution type is unknown.");
                break;
        }
    }

    private static bool IsFileExtension(string? extension) =>
        !string.IsNullOrEmpty(extension) && extension.All(char.IsAsciiLetterOrDigit);

    private static void AddToCatalog<T>(IDictionary<string, IContributionCatalogEntry<T>> entries,
        IModule module, IContribution contribution)
    {
        if (contribution.Instance is not T instance)
        {
            Reject(contribution, $"The contribution class does not implement '{typeof(T).Name}'.");
            return;
        }

        entries.Add(contribution.Id, new ContributionCatalogEntry<T>
        {
            Module = module,
            Contribution = contribution,
            Instance = instance
        });
    }

    private bool IsRegistered(string contributionId)
    {
        return _catalog.DatabaseAnalyses.ContainsKey(contributionId)
            || _catalog.DiagramGenerators.ContainsKey(contributionId)
            || _catalog.DiagramViewers.ContainsKey(contributionId)
            || _catalog.SqlSyntaxes.ContainsKey(contributionId)
            || _catalog.SqlExecutions.ContainsKey(contributionId);
    }

    private static bool IsComplete(IModule module)
    {
        return !string.IsNullOrWhiteSpace(module.Name)
            && !string.IsNullOrWhiteSpace(module.Version);
    }

    private static bool IsComplete(IContribution contribution)
    {
        return !string.IsNullOrWhiteSpace(contribution.Id)
            && !string.IsNullOrWhiteSpace(contribution.Label)
            && !string.IsNullOrWhiteSpace(contribution.Description);
    }

    private static void Reject(IContribution contribution, string reason)
    {
        contribution.Instance = null;
        contribution.Status = ContributionLoadStatusEnum.NotLoaded;
        contribution.ErrorMessage = reason;
    }

    private void LogErrors(IModule module)
    {
        var path = module.FilePath;

        foreach (var contribution in module.Contributions.Where(item => item.Status == ContributionLoadStatusEnum.NotLoaded))
            _logger.Log(LogLevelEnum.Warning,
                $"Contribution '{contribution.Id}' not loaded from '{path}': {contribution.ErrorMessage}");

        if (module.Status == ModuleLoadStatusEnum.NotLoaded)
            _logger.Log(LogLevelEnum.Error, $"Module not loaded from '{path}': {module.ErrorMessage}");
    }
}
