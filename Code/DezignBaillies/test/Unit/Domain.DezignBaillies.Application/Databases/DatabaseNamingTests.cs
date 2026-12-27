using DezignBaillies.Application.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseNamingTests
{
    [Theory]
    [InlineData("MaDb", "", "MaDb")]
    [InlineData("MaDb", "Other", "MaDb")]
    [InlineData("MaDb", "MaDb", "MaDb-2")]
    [InlineData("MaDb", "MaDb,MaDb-2", "MaDb-3")]
    [InlineData("MaDb", "MaDb,MaDb-3", "MaDb-2")]
    [InlineData("MaDb", "MaDb-2", "MaDb")]
    [InlineData("MaDb", "madb,MADB-2", "MaDb-3")]
    [InlineData("Été", "éTÉ", "Été-2")]
    [InlineData("MaDb-2", "MaDb-2", "MaDb-2-2")]
    [InlineData(" MaDb ", "MaDb", "MaDb-2")]
    [InlineData("", "MaDb", "")]
    public void FirstFreeNameIsProposed(string baseName, string usedNames, string expected)
    {
        Assert.Equal(expected, new DatabaseNaming(usedNames.Split(',', StringSplitOptions.RemoveEmptyEntries)).Propose(baseName));
    }

    [Theory]
    [InlineData("MaDb-2", null)]
    [InlineData("", "Enter a name.")]
    [InlineData("  ", "Enter a name.")]
    [InlineData(" MADB ", "The name 'MADB' is already used.")]
    [InlineData("ÉTÉ", "The name 'ÉTÉ' is already used.")]
    public void OnlyFreeNamesAreAccepted(string name, string? expected)
    {
        Assert.Equal(expected, new DatabaseNaming(["MaDb", "été"]).GetError(name));
    }
}
