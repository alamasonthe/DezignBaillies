namespace PersistenceSqlite.Dtos;

// Two models can have the same name, when a database is removed and another one takes its name.
public class DisplayModelDto
{
    public int Id { get; set; }
    public required string Name { get; set; }

    // Null until the user changes them.
    public DisplaySettingsDto? Settings { get; set; }
}
