using DezignBaillies.Contracts.Contributions.Type;

namespace DezignBaillies.Contracts.Modules
{
    public interface IDbProviderModule
    {
        IModuleInfo Info { get; set; }
        IDatabaseSchemaExtractor SchemaExtractor { get; set; }
        IList<IConnectionPage> ConnectionPages { get; set; }
    }
}
