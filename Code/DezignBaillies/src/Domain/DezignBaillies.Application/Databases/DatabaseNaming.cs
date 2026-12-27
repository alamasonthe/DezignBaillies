using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DatabaseNaming : IDatabaseNaming
{
    private IList<string> _usedNames;

    public DatabaseNaming(IList<string> usedNames)
    {
        _usedNames = usedNames;
    }

    public string Propose(string baseName)
    {
        baseName = baseName.Trim();
        var name = baseName;
        for (var number = 2; IsUsed(name); number++)
            name = $"{baseName}-{number}";

        return name;
    }

    public string? GetError(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return "Enter a name.";

        return IsUsed(name) ? $"The name '{name}' is already used." : null;
    }

    private bool IsUsed(string name) => _usedNames.Contains(name, StringComparer.OrdinalIgnoreCase);
}
