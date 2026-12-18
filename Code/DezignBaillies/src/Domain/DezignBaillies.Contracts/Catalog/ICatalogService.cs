namespace DezignBaillies.Contracts.Catalog;

public interface ICatalogService
{
    Task<IModuleCatalog> BuildAsync(string root);
}
