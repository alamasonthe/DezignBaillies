using System.Text.RegularExpressions;
using DezignBaillies.Application;
using DezignBaillies.Contracts;
using Xunit;

namespace Naming;

[Trait("Nature", "Naming")]
public class SemanticTests
{
    private string SolutionFolder { get; set; } = FindSolutionFolder();
    private TermDictionary Dictionary { get; set; }

    public SemanticTests()
    {
        Dictionary = TermDictionary.Load(Path.Combine(SolutionFolder, "test", "Naming", "DezignBaillies.NamingTests", "Dictionary.txt"));
        Assert.NotEmpty(Dictionary.Terms);
    }

    [Fact]
    public void EveryTermOfTheDictionaryIsDefinedInTheDocumentation()
    {
        var folder = Path.Combine(SolutionFolder, "..", "..", "docs", "Vocabulaire");
        var defined = Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).SelectMany(File.ReadLines)
            .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
            .SelectMany(line => Regex.Matches(line.Split(" | ")[0], "`([A-Za-z]+)`")).Select(match => match.Groups[1].Value).ToHashSet();

        Assert.Empty(Dictionary.Terms.Where(term => !defined.Contains(term)));
    }

    // This test fails until every word of the domain is validated. Its message shows the remaining work.
    [Fact]
    public void NamesOfTheDomainContainOnlyTermsOfTheDictionary()
    {
        var names = DomainNames.Read(typeof(IEntityFactory).Assembly, typeof(EntityFactory).Assembly);
        Assert.NotEmpty(names);

        var unknown = names.SelectMany(item => Dictionary.FindUnknownWords(item.Key).Distinct().Select(word => (Word: word, Place: item.Value))).ToList();
        var words = unknown.GroupBy(item => item.Word).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).ToList();
        var invalidCount = unknown.Select(item => item.Place).Distinct().Count();

        Assert.True(words.Count == 0, $"{words.Count} words are not in the dictionary. They are in {invalidCount} of the {names.Count} names of the domain.\n"
            + string.Join("\n", words.Select(group => $"{group.Key} ({group.Count()}): {string.Join(", ", group.Select(item => item.Place).Order(StringComparer.Ordinal).Take(3))}")));
    }

    [Theory]
    [InlineData("DatabaseObjectType", "")]
    [InlineData("DatabaseRepositories", "")]
    [InlineData("DatabaseObjectTypeAdapter", "Adapter")]
    [InlineData("ObjectTypeDatabase", "Object Type")]
    [InlineData("SQLSchemaName2", "SQL 2")]
    public void UnknownWordsAreFoundInAName(string name, string expected) => Assert.Equal(expected, string.Join(' ', Dictionary.FindUnknownWords(name)));

    private static string FindSolutionFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "DezignBaillies.slnx")))
            folder = folder.Parent;
        Assert.NotNull(folder);
        return folder.FullName;
    }
}
