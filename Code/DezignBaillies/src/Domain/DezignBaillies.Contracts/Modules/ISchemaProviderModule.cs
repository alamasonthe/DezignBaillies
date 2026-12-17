using DezignBaillies.Contracts.Contributions.Type;

namespace DezignBaillies.Contracts.Modules
{
    public interface ISchemaProviderModule
    {
        IModuleInfo Info { get; set; }
        IDiagramBuilder DiagramBuilder { get; set; }
        IList<IViewerPage> ViewerPages { get; set; }
    }
}
