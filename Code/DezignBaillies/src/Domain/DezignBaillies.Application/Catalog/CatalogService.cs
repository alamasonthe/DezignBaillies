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
        if (module.ErrorMessage is not null)
            return;

        if (!IsComplete(module.ModuleInfo))
        {
            module.ErrorMessage = "The module name or version is missing.";
            foreach (var contribution in module.Contributions)
                Reject(contribution, "The module was rejected.");
            return;
        }

        foreach (var contribution in module.Contributions)
            RegisterContribution(module.ModuleInfo, contribution);

        if (module.Contributions.All(contribution => contribution.ErrorMessage is not null))
            module.ErrorMessage = "The module has no working contribution.";
    }

    private void RegisterContribution(IModuleInfo module, IContributionLoadResult contribution)
    {
        if (contribution.ErrorMessage is not null)
            return;

        var info = contribution.ContributionInfo;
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
            default:
                Reject(contribution, "The contribution type is unknown.");
                break;
        }
    }

    private static void AddToCatalog<T>(IDictionary<string, ICatalogEntry<T>> entries,
        IModuleInfo module, IContributionLoadResult contribution)
    {
        if (contribution.Instance is not T instance)
        {
            Reject(contribution, $"The contribution class does not implement '{typeof(T).Name}'.");
            return;
        }

        entries.Add(contribution.ContributionInfo.Id, new CatalogEntry<T>
        {
            ModuleInfo = module,
            ContributionInfo = contribution.ContributionInfo,
            Instance = instance
        });
    }

    private bool IsRegistered(string contributionId)
    {
        return _catalog.DatabaseAnalyses.ContainsKey(contributionId)
            || _catalog.DiagramGenerators.ContainsKey(contributionId)
            || _catalog.DiagramViewers.ContainsKey(contributionId);
    }

    private static bool IsComplete(IModuleInfo module)
    {
        return !string.IsNullOrWhiteSpace(module.Name)
            && !string.IsNullOrWhiteSpace(module.Version);
    }

    private static bool IsComplete(IContributionInfo contribution)
    {
        return !string.IsNullOrWhiteSpace(contribution.Id)
            && !string.IsNullOrWhiteSpace(contribution.Label)
            && !string.IsNullOrWhiteSpace(contribution.Description);
    }

    private static void Reject(IContributionLoadResult contribution, string reason)
    {
        contribution.Instance = null;
        contribution.ErrorMessage = reason;
    }

    private void LogErrors(IModuleLoadResult module)
    {
        var path = module.ModuleInfo.FilePath;

        foreach (var contribution in module.Contributions.Where(item => item.ErrorMessage is not null))
            _logger.Log(LogLevelEnum.Warning,
                $"Contribution '{contribution.ContributionInfo.Id}' not loaded from '{path}': {contribution.ErrorMessage}");

        if (module.ErrorMessage is not null)
            _logger.Log(LogLevelEnum.Error, $"Module not loaded from '{path}': {module.ErrorMessage}");
    }
}
