using System.Globalization;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseExplorationService : IDatabaseExplorationService
{
    private static string NeighborLevelsKey { get; set; } = "NeighborLevels";
    private static int DefaultNeighborLevels { get; set; } = 2;
    private static string FullDiagramTableLimitKey { get; set; } = "FullDiagramTableLimit";
    private static int DefaultFullDiagramTableLimit { get; set; } = 50;

    private IDatabaseRepository _repository;
    private IEntityFactory _factory;
    private ISettingsService _settings;

    public DatabaseExplorationService(IDatabaseRepository repository, IEntityFactory factory, ISettingsService settings)
    {
        _repository = repository;
        _factory = factory;
        _settings = settings;
    }

    public IList<int> AvailableLevels { get; set; } = [1, 2, 3, 4, 5];

    public async Task<int> GetDefaultLevelsAsync()
    {
        return await GetNumberAsync(NeighborLevelsKey) is { } levels && AvailableLevels.Contains(levels) ? levels : DefaultNeighborLevels;
    }

    public async Task<bool> IsLargeAsync(IDatabaseStructure structure)
    {
        var limit = await GetNumberAsync(FullDiagramTableLimitKey) ?? DefaultFullDiagramTableLimit;
        return structure.Schemas.Sum(schema => schema.Tables.Count) > limit;
    }

    public async Task<IDatabaseStructure> LoadStructureAsync(IDatabase database)
    {
        // The persistence may work synchronously, so the reading runs in the background.
        var structure = database.Id is { } id ? await Task.Run(() => _repository.GetStructureAsync(id)) : null;
        return structure ?? throw new InvalidOperationException("The database has not been analyzed.");
    }

    public IDatabaseStructure GetNeighborhood(IDatabaseStructure structure, ITable table, int levels)
    {
        return CreateSubset(structure, FindNeighborhood(structure, table, levels));
    }

    private async Task<int?> GetNumberAsync(string key)
    {
        var value = await _settings.GetSetting(key);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static HashSet<ITable> FindNeighborhood(IDatabaseStructure structure, ITable table, int levels)
    {
        var links = structure.Schemas.SelectMany(schema => schema.Tables)
            .SelectMany(source => source.ForeignKeys, (source, key) => (Source: source, Target: key.ReferencedTable))
            .ToList();
        var neighbors = links.Concat(links.Select(link => (Source: link.Target, Target: link.Source)))
            .ToLookup(link => link.Source, link => link.Target);

        var found = new HashSet<ITable> { table };
        IList<ITable> level = [table];
        for (var index = 0; index < levels; index++)
            level = level.SelectMany(item => neighbors[item]).Where(found.Add).ToList();
        return found;
    }

    private IDatabaseStructure CreateSubset(IDatabaseStructure structure, HashSet<ITable> tables)
    {
        // The tables are copied, because the foreign keys toward the other tables are removed.
        var copies = tables.ToDictionary(table => table, table =>
            _factory.CreateTable(table.SchemaName, table.Name, table.Columns, table.PrimaryKey, []));
        foreach (var (table, copy) in copies)
        {
            foreach (var key in table.ForeignKeys.Where(key => tables.Contains(key.ReferencedTable)))
                copy.ForeignKeys.Add(_factory.CreateForeignKey(key.Name, copies[key.ReferencedTable], key.ColumnPairs));
        }

        return _factory.CreateDatabaseStructure(structure.Schemas
            .Select(schema => _factory.CreateSchema(schema.Id, schema.Name,
                schema.Tables.Where(tables.Contains).Select(table => copies[table]).ToList(), [], []))
            .Where(schema => schema.Tables.Count > 0)
            .ToList());
    }
}
