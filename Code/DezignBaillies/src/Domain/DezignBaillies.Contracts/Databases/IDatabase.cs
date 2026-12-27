namespace DezignBaillies.Contracts.Databases;

public interface IDatabase
{
    int? Id { get; set; }
    string Name { get; set; }
    string? Description { get; set; }
    IConnectionSettings? ConnectionSettings { get; set; }
    IDatabaseStructure Structure { get; set; }
}
