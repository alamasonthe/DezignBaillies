using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using Microsoft.Extensions.DependencyInjection;

namespace DezignBaillies.ViewModels;

/// <summary>
/// Creates the view models that do not live as long as the application. Their services come from the container.
/// The caller disposes what it receives.
/// </summary>
public class ViewModelFactory(IServiceProvider services, PanelsViewModel panels, ISqlSyntaxService syntaxes)
{
    public WorkspaceViewModel CreateWorkspace(IDatabase database, bool isAnalyzed)
    {
        var perspectives = ActivatorUtilities.CreateInstance<PerspectivesViewModel>(services, database);
        var selection = ActivatorUtilities.CreateInstance<DiagramSelectionViewModel>(services, perspectives);
        var options = ActivatorUtilities.CreateInstance<DiagramOptionsViewModel>(services, database, selection);
        var diagram = ActivatorUtilities.CreateInstance<DiagramViewModel>(services, database, perspectives);
        var favorites = ActivatorUtilities.CreateInstance<FavoriteMarksViewModel>(services, database, selection, options, diagram);
        var content = ActivatorUtilities.CreateInstance<ObjectContentViewModel>(services, database, panels);
        var documentation = ActivatorUtilities.CreateInstance<DocumentationViewModel>(services, database);
        var workspace = ActivatorUtilities.CreateInstance<WorkspaceViewModel>(services, database, isAnalyzed, selection, options, diagram, favorites, content, documentation);
        workspace.Panels = panels;
        workspace.SqlSyntax = syntaxes.GetSyntax(database);
        return workspace;
    }

    public ComparisonViewModel CreateComparison() =>
        ActivatorUtilities.CreateInstance<ComparisonViewModel>(services, ActivatorUtilities.CreateInstance<MigrationScriptViewModel>(services));

    public DisplaySettingsViewModel CreateDisplaySettings() => ActivatorUtilities.CreateInstance<DisplaySettingsViewModel>(services);
}
