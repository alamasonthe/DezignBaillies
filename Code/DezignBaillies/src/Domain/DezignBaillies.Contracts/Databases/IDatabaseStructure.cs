namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseStructure
{
    IList<ISchema> Schemas { get; set; }
}
