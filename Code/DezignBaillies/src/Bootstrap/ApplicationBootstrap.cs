using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Display;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class ApplicationBootstrap
{
    internal static void InitializeApplication(this IServiceCollection services)
    {
        services.AddSingleton<IEntityFactory, EntityFactory>();
        services.AddSingleton<IDatabaseService, DatabaseService>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDatabaseStructureService, DatabaseStructureService>();
        services.AddSingleton<IObjectDependencyService, ObjectDependencyService>();
        services.AddSingleton<ITableExplorationService, TableExplorationService>();
        services.AddSingleton<IDiagramContentService, DiagramContentService>();
        services.AddSingleton<IDatabaseDiagramService, DatabaseDiagramService>();
        services.AddSingleton<IDefaultDisplayService, DefaultDisplayService>();
        services.AddSingleton<IPerspectiveService, PerspectiveService>();
        services.AddSingleton<IFavoriteService, FavoriteService>();
        services.AddSingleton<IDisplayModelService, DisplayModelService>();
        services.AddSingleton<IDatabaseComparisonService, DatabaseComparisonService>();
        services.AddSingleton<IDatabaseMigrationService, DatabaseMigrationService>();
        services.AddSingleton<IDatabaseDocumentationService, DatabaseDocumentationService>();
    }
}
