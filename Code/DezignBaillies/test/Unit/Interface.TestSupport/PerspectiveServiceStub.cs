using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

// The real rules, without the reading in the background.
public class PerspectiveServiceStub(PerspectiveRepositoryStub repository) : IPerspectiveService
{
    private PerspectiveService Rules { get; set; } = new(repository, new EntityFactory());

    public Task<IList<IPerspective>> GetAllAsync(IDatabase database) => repository.GetAllAsync(database);

    public string? GetError(string name, int tableCount, IList<IPerspective> perspectives) => Rules.GetError(name, tableCount, perspectives);

    public async Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
        IList<(string? SchemaName, string TableName)> tables, ISet<(string? SchemaName, string TableName, string ColumnName)> favoriteColumns)
    {
        var perspective = new EntityFactory().CreatePerspective(previous?.Id, name.Trim(), tables, favoriteColumns);
        await repository.GetAllAsync(database);
        await (previous is null ? repository.AddAsync(database, perspective) : repository.UpdateAsync(database, perspective));
        return (perspective, null);
    }

    public Task SaveFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite) => isFavorite
        ? repository.AddFavoriteAsync(database, perspective, column)
        : repository.RemoveFavoriteAsync(database, perspective, column);

    public Task DeleteAsync(IDatabase database, IPerspective perspective) => repository.DeleteAsync(database, perspective);

    public IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective) => Rules.FindTables(structure, perspective);
}
