using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

// The real rules, without the reading in the background.
public class PerspectiveServiceStub(PerspectiveStorageStub storage) : IPerspectiveService
{
    private PerspectiveService Rules { get; set; } = new(storage, new EntityFactory());

    public Task<IList<IPerspective>> GetAllAsync(IDatabase database) => storage.GetAllAsync(database);

    public string? GetError(string name, int tableCount, IList<IPerspective> perspectives) => Rules.GetError(name, tableCount, perspectives);

    public async Task<(IPerspective? Perspective, string? ErrorMessage)> SaveAsync(IDatabase database, IPerspective? previous, string name,
        IList<(string SchemaName, string TableName)> tables, ISet<(string SchemaName, string TableName, string ColumnName)> favoriteColumns)
    {
        var perspective = new EntityFactory().CreatePerspective(previous?.Id, name.Trim(), tables, favoriteColumns);
        await storage.GetAllAsync(database);
        await (previous is null ? storage.AddAsync(database, perspective) : storage.UpdateAsync(database, perspective));
        return (perspective, null);
    }

    public Task SaveFavoriteAsync(IDatabase database, IPerspective perspective, (string SchemaName, string TableName, string ColumnName) column, bool isFavorite) => isFavorite
        ? storage.AddFavoriteAsync(database, perspective, column)
        : storage.RemoveFavoriteAsync(database, perspective, column);

    public Task DeleteAsync(IDatabase database, IPerspective perspective) => storage.DeleteAsync(database, perspective);

    public IList<ITable> FindTables(IDatabaseStructure structure, IPerspective perspective) => Rules.FindTables(structure, perspective);
}
