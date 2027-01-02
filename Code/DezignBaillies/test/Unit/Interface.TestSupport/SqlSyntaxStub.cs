using System.Text;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class SqlSyntaxStub : ISqlSyntax
{
    public IList<string> Keywords { get; set; } = ["SELECT", "FROM", "WHERE", "AS", "CREATE", "VIEW", "CASE", "WHEN", "THEN", "ELSE", "END"];
    public IList<string> Types { get; set; } = ["INT"];
    public IList<string> Functions { get; set; } = ["COUNT", "COALESCE"];
    public IList<ISqlSpan> Spans { get; set; } =
    [
        new SqlSpanStub { Kind = SqlSpanEnum.Comment, Start = "--" },
        new SqlSpanStub { Kind = SqlSpanEnum.Comment, Start = "/*", End = "*/", IsNested = true },
        new SqlSpanStub { Kind = SqlSpanEnum.Text, Start = "'", End = "'", IsEndEscapedByDoubling = true },
        new SqlSpanStub { Kind = SqlSpanEnum.Text, Start = "N'", End = "'", IsEndEscapedByDoubling = true },
        new SqlSpanStub { Kind = SqlSpanEnum.Name, Start = "[", End = "]", IsEndEscapedByDoubling = true },
        new SqlSpanStub { Kind = SqlSpanEnum.Name, Start = "\"", End = "\"", IsEndEscapedByDoubling = true }
    ];
    public string VariablePrefixes { get; set; } = "@";
    public string NameCharacters { get; set; } = "_@#$";
    public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);

    public IList<ISqlError>? Check(string script) => null;
    public string? WriteMigration(IDatabaseMigration migration) => null;
    public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => $"CREATE TABLE {table.Name}";
    public string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount) => null;
}
