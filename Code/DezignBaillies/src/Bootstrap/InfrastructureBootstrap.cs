using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Persistence;
using DocumentationHtml;
using DocumentationMarkdown;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite;
using TextFiles;

namespace Bootstrap;

internal static class InfrastructureBootstrap
{
    internal static void InitializeInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsStorage, SettingsJson.JsonSettingsStorage>();
        services.AddSingleton<ILogger, MiniFileLogger.Logger>();
        services.AddSingleton<ITextProtection, TextProtectionDpapi.TextProtection>();

        services.AddSingleton<ApplicationStorage>();
        services.AddSingleton<IApplicationStorage>(provider => provider.GetRequiredService<ApplicationStorage>());
        services.AddSingleton<IDatabaseStorage, DatabaseStorage>();
        services.AddSingleton<IDatabaseStructureStorage, DatabaseStructureStorage>();
        services.AddSingleton<IPerspectiveStorage, PerspectiveStorage>();
        services.AddSingleton<IFavoriteStorage, FavoriteStorage>();
        services.AddSingleton<IDisplayModelStorage, DisplayModelStorage>();
        services.AddSingleton<ITextFileStorage, TextFileStorage>();

        // The screen proposes them in this order.
        services.AddSingleton<IDocumentationFormat, HtmlDocumentationFormat>();
        services.AddSingleton<IDocumentationFormat, MarkdownDocumentationFormat>();
    }
}
