using DezignBaillies.Contracts.Contributions.Type;

namespace DezignBaillies.Contracts.Modules.Type
{
    public interface IDbProviderModule
    {
        IModuleInfo Info { get; set; }
        IDatabaseSchemaExtractor SchemaExtractor { get; set; }
        IConnectionPage ConnectionPage { get; set; }
    }
}
