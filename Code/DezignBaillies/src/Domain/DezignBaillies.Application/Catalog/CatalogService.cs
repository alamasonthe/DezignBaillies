using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService
{
    private IModuleProvider _moduleProvider;
    private IFeatureCatalog _catalog;
    private IModuleLoadReport _report;
    private ILogger _logger;

    public CatalogService(IModuleProvider moduleProvider, IFeatureCatalog catalog,
        IModuleLoadReport report, ILogger logger)
    {
        _moduleProvider = moduleProvider;
        _catalog = catalog;
        _report = report;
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
                _report.Modules.Add(module);
            }
        }
        catch (Exception error)
        {
            // The application must start even when the modules cannot be read.
            _logger.Log(LogLevelEnum.Error, $"The modules could not be loaded: {error.Message}");
        }
    }

    private void RegisterModule(IModuleLoadResult module)
    {
        if (module.Status != ModuleLoadStatusEnum.Loaded)
            return;

        if (!IsComplete(module.Module))
        {
            module.Status = ModuleLoadStatusEnum.NotLoaded;
            module.ErrorMessage = "The module name or version is missing.";
            foreach (var contribution in module.Contributions)
                Reject(contribution, "The module was rejected.");
            return;
        }

        foreach (var contribution in module.Contributions)
            RegisterContribution(module.Module, contribution);

        SetModuleStatus(module);
    }

    private static void SetModuleStatus(IModuleLoadResult module)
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

    private void RegisterContribution(IModule module, IContributionLoadResult contribution)
    {
        if (contribution.Status != ContributionLoadStatusEnum.Loaded)
            return;

        var info = contribution.Contribution;
        if (!IsComplete(info))
        {
            Reject(contribution, "The contribution id, label or description is missing.");
            return;
        }

        if (IsRegistered(info.Id))
        {
            Reject(contribution, $"The contribution id '{info.Id}' is already used.");
            return;
        }

        if (info.Type is ContributionTypeEnum.DiagramGeneration or ContributionTypeEnum.DiagramVisualization
            && string.IsNullOrWhiteSpace(info.DiagramFormat))
        {
            Reject(contribution, "The diagram format is missing.");
            return;
        }

        if (info.Type == ContributionTypeEnum.DiagramGeneration && !IsFileExtension(info.FileExtension))
        {
            Reject(contribution, "The file extension is missing or contains other characters than letters and digits.");
            return;
        }

        if (info.Type == ContributionTypeEnum.SqlSyntax && string.IsNullOrWhiteSpace(info.SqlDialect))
        {
            Reject(contribution, "The SQL dialect is missing.");
            return;
        }

        switch (info.Type)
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
        IModule module, IContributionLoadResult contribution)
    {
        if (contribution.Instance is not T instance)
        {
            Reject(contribution, $"The contribution class does not implement '{typeof(T).Name}'.");
            return;
        }

        entries.Add(contribution.Contribution.Id, new ContributionCatalogEntry<T>
        {
            Module = module,
            Contribution = contribution.Contribution,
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

    private static void Reject(IContributionLoadResult contribution, string reason)
    {
        contribution.Instance = null;
        contribution.Status = ContributionLoadStatusEnum.NotLoaded;
        contribution.ErrorMessage = reason;
    }

    private void LogErrors(IModuleLoadResult module)
    {
        var path = module.Module.FilePath;

        foreach (var contribution in module.Contributions.Where(item => item.Status == ContributionLoadStatusEnum.NotLoaded))
            _logger.Log(LogLevelEnum.Warning,
                $"Contribution '{contribution.Contribution.Id}' not loaded from '{path}': {contribution.ErrorMessage}");

        if (module.Status == ModuleLoadStatusEnum.NotLoaded)
            _logger.Log(LogLevelEnum.Error, $"Module not loaded from '{path}': {module.ErrorMessage}");
    }
}
