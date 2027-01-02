using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Contributions;

public interface IContribution
{
    string Id { get; set; }

    // Null when the manifest declares a type the application does not know.
    ContributionTypeEnum? Type { get; set; }

    /// <summary>
    /// Format of the diagram, for example "drawio", or null for the other contributions. It is also the name
    /// of the settings section, so all the generators of the same format share their settings.
    /// </summary>
    string? DiagramFormat { get; set; }

    /// <summary>Extension of the generated files, without a dot, or null for the contributions that generate nothing.</summary>
    string? FileExtension { get; set; }

    /// <summary>
    /// SQL dialect, for example "sqlite". It links the analysis of a database to the syntax of its SQL texts, even from another module.
    /// Null for the diagrams, and for an analysis without dialect.
    /// </summary>
    string? SqlDialect { get; set; }

    string Label { get; set; }
    string Description { get; set; }
    ContributionLoadStatusEnum Status { get; set; }

    /// <summary>The object created from the contribution class, or null when the contribution is not loaded.</summary>
    object? Instance { get; set; }

    /// <summary>Why the contribution is not loaded, or null.</summary>
    string? ErrorMessage { get; set; }
}
