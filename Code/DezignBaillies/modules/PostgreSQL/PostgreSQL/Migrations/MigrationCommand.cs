namespace PostgreSQL.Migrations;

/// <summary>One command of the script with its explanation.</summary>
internal class MigrationCommand
{
    internal required string Description { get; set; }
    internal string? Sql { get; set; }
    internal CommandKindEnum Kind { get; set; }
    internal IList<MigrationWarning> Warnings { get; set; } = [];

    internal static MigrationCommand Create(string description, string sql, params IEnumerable<MigrationWarning?> warnings) =>
        new() { Description = description, Sql = sql, Warnings = warnings.OfType<MigrationWarning>().ToList() };

    internal static MigrationCommand CreateInactive(string description, string sql, params IEnumerable<MigrationWarning?> warnings) =>
        new() { Description = description, Sql = sql, Kind = CommandKindEnum.Inactive, Warnings = warnings.OfType<MigrationWarning>().ToList() };

    internal static MigrationCommand CreateOmission(string text) => new() { Description = text, Kind = CommandKindEnum.Omission };
}
