using System.Globalization;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Documentation;

public class DatabaseDocumentationService(IObjectDependencyService dependencies, TimeProvider time) : IDatabaseDocumentationService
{
    public IDatabaseDocumentation Create(IDatabase database, string? databaseType, IDatabaseStructure structure)
    {
        var chapters = new SheetWriter(dependencies.FindUsers(structure)).CreateChapters(structure);
        var counts = chapters.Select(chapter => chapter.Sheets.Count == 1 ? $"1 {chapter.Sheets[0].Kind}" : $"{chapter.Sheets.Count} {DocumentationText.Uncapitalize(chapter.Title)}");
        var parts = (string.IsNullOrEmpty(databaseType) ? counts : counts.Prepend(databaseType)).ToList();
        return new DatabaseDocumentation
        {
            DatabaseName = database.Name,
            Summary = chapters.Count == 0 ? string.Join(", ", parts.Append("no object")) : string.Join(", ", parts),
            AnalysisText = database.LastAnalyzedAt is { } date ? GetAnalysisText(date) : null,
            Notices = GetNotices(structure),
            Chapters = chapters,
            AbsentKindsText = GetAbsentKindsText(structure)
        };
    }

    private static string GetAbsentKindsText(IDatabaseStructure structure)
    {
        var kinds = structure.SpecificKinds.Where(kind => kind.Objects.Count == 0 && kind.Reading.State == ReadingStateEnum.Complete).ToList();
        return kinds.Count == 0 ? "" : $"None in this database: {GetNames(kinds)}";
    }

    private static string GetNames(IEnumerable<ISpecificKind> kinds) => string.Join(", ", kinds.Select(kind => DocumentationText.Uncapitalize(kind.PluralName)));

    // The files can be read in another country, so the month is written in letters.
    private string GetAnalysisText(DateTimeOffset date) =>
        $"Analyzed on {TimeZoneInfo.ConvertTime(date, time.LocalTimeZone).ToString("d MMMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture)}";

    private List<string> GetNotices(IDatabaseStructure structure)
    {
        var notices = structure.Readings.Values
            .Where(reading => reading.State == ReadingStateEnum.Partial)
            .Select(reading => $"The analysis could not read everything. {reading.Reason}".TrimEnd())
            .Distinct().ToList();

        // A structure saved by a version that did not know these objects has no reading for them.
        if (!structure.Readings.TryGetValue(StructureKindEnum.SpecificObjects, out var specific) || specific.State == ReadingStateEnum.NotRead)
            notices.Add($"The objects that only this type of database has were not read. {specific?.Reason ?? "Analyze the database again to see them."}");

        // The same reason often hides several kinds of objects.
        var kinds = structure.SpecificKinds.Where(kind => kind.Reading.State != ReadingStateEnum.Complete).GroupBy(kind => (kind.Reading.State, kind.Reading.Reason));
        notices.AddRange(kinds.Select(group => (group.Key.State == ReadingStateEnum.NotRead ? "These objects were not read" : "The analysis could not read everything about these objects")
            + $": {GetNames(group)}. {group.Key.Reason}".TrimEnd()));
        if (structure.TextsError is { } error)
            notices.Add(error);

        var unknownCount = structure.Schemas
            .SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions))
            .Count(source => dependencies.FindTables(source) is null);
        if (unknownCount > 0)
            notices.Add($"The tables used by {DocumentationText.Count(unknownCount, "object")} are not known, so some uses may be missing.");
        return notices;
    }
}
