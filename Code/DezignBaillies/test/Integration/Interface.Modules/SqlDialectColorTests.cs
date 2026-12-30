using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using Xunit;

namespace Integration;

/// <summary>The colors of the SQL texts, with the dialects of the real modules.</summary>
[Trait("Nature", "Integration")]
public class SqlDialectColorTests
{
    [Fact]
    public async Task SQLiteGivesItsOwnDialect()
    {
        // SQLite has no nested comment, and other names and parameters.
        var syntax = await GetSyntaxAsync("sqlite.database-analysis");
        Assert.Equal(["/* /* */:Comment", "SELECT:Keyword", "ifnull:Type", "?1:Variable", ":name:Variable", "X'0A':Text", "LIMIT:Keyword", "5:Number"],
            SqlColorReader.GetColors("/* /* */ SELECT ifnull(`from`, ?1), :name, X'0A' LIMIT 5", syntax));
    }

    [Theory]
    [InlineData("AS $function$\nBEGIN -- it's\nRETURN 'a';\nEND\n$function$ SELECT",
        "AS:Keyword $function$:Text BEGIN:Keyword -- it's:Comment RETURN:Keyword 'a':Text END:Keyword $function$:Text SELECT:Keyword")]
    [InlineData("$procedure$ x := $q$It's\nSELECT$q$; END $procedure$ IF", "$procedure$:Text $q$It's:Text SELECT$q$:Text END:Keyword $procedure$:Text IF:Keyword")]
    [InlineData("$$it's$$ || $1 || E'It\\'s' || E'a\\\\' AS", "$$it's$$:Text $1:Variable E'It\\'s':Text E'a\\\\':Text AS:Keyword")]
    [InlineData("'a\\' AS a$b$ IS", "'a\\':Text AS:Keyword IS:Keyword")]
    [InlineData("/* /* */ SELECT */ \"from\".\"a\"\"b\" id::integer", "/* /* */ SELECT */:Comment /* */:Comment integer:Type")]
    public async Task PostgreSQLColorsTheBodiesBetweenDollars(string text, string expected)
    {
        Assert.Equal(expected, string.Join(' ', SqlColorReader.GetColors(text, await GetSyntaxAsync("postgresql.database-analysis"))));
    }

    private static async Task<ISqlSyntax> GetSyntaxAsync(string analysisId)
    {
        using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
        await provider.InitializeModulesAsync();
        var factory = provider.GetRequiredService<IEntityFactory>();
        var database = factory.CreateDatabase(1, "Sales", null, factory.CreateConnectionSettings(analysisId, "{}"), null,
            factory.CreateDatabaseStructure([]));
        var syntax = provider.GetRequiredService<ISqlSyntaxService>().GetSyntax(database);
        Assert.NotNull(syntax);
        return syntax;
    }
}
