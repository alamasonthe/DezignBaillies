using System.Text;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;
using SQLite.Migrations;

namespace SQLite;

/// <summary>
/// The SQL of SQLite. The words come from its documentation: keywords, usual names of types (datatype3), and core, aggregate, date,
/// math, window and JSON functions.
/// </summary>
public class SqlSyntax : ISqlSyntax
{
    public IList<string> Keywords { get; set; } = GetWords("""
        ABORT ACTION ADD AFTER ALL ALTER ALWAYS ANALYZE AND AS ASC ATTACH AUTOINCREMENT BEFORE BEGIN BETWEEN BY CASCADE CASE CAST CHECK
        COLLATE COLUMN COMMIT CONFLICT CONSTRAINT CREATE CROSS CURRENT CURRENT_DATE CURRENT_TIME CURRENT_TIMESTAMP DATABASE DEFAULT
        DEFERRABLE DEFERRED DELETE DESC DETACH DISTINCT DO DROP EACH ELSE END ESCAPE EXCEPT EXCLUDE EXCLUSIVE EXISTS EXPLAIN FAIL FILTER
        FIRST FOLLOWING FOR FOREIGN FROM FULL GENERATED GLOB GROUP GROUPS HAVING IF IGNORE IMMEDIATE IN INDEX INDEXED INITIALLY INNER
        INSERT INSTEAD INTERSECT INTO IS ISNULL JOIN KEY LAST LEFT LIKE LIMIT MATCH MATERIALIZED NATURAL NO NOT NOTHING NOTNULL NULL NULLS
        OF OFFSET ON OR ORDER OTHERS OUTER OVER PARTITION PLAN PRAGMA PRECEDING PRIMARY QUERY RAISE RANGE RECURSIVE REFERENCES REGEXP
        REINDEX RELEASE RENAME REPLACE RESTRICT RETURNING RIGHT ROLLBACK ROW ROWS SAVEPOINT SELECT SET TABLE TEMP TEMPORARY THEN TIES TO
        TRANSACTION TRIGGER UNBOUNDED UNION UNIQUE UPDATE USING VACUUM VALUES VIEW VIRTUAL WHEN WHERE WINDOW WITH WITHOUT
        """);

    public IList<string> Types { get; set; } = GetWords("""
        BIGINT BLOB BOOLEAN CHARACTER CLOB DATE DATETIME DECIMAL DOUBLE FLOAT INT INT2 INT8 INTEGER MEDIUMINT NCHAR NUMERIC NVARCHAR REAL
        SMALLINT TEXT TINYINT UNSIGNED VARCHAR
        """);

    public IList<string> Functions { get; set; } = GetWords("""
        ABS ACOS ACOSH ASIN ASINH ATAN ATAN2 ATANH AVG CAST CEIL CEILING CHANGES CHAR COALESCE CONCAT CONCAT_WS COS COSH COUNT CUME_DIST
        DATE DATETIME DEGREES DENSE_RANK EXP FIRST_VALUE FLOOR FORMAT GLOB GROUP_CONCAT HEX IF IFNULL IIF INSTR JSON JSONB JSONB_ARRAY
        JSONB_ARRAY_INSERT JSONB_EACH JSONB_EXTRACT JSONB_GROUP_ARRAY JSONB_GROUP_OBJECT JSONB_INSERT JSONB_OBJECT JSONB_PATCH
        JSONB_REMOVE JSONB_REPLACE JSONB_SET JSONB_TREE JSON_ARRAY JSON_ARRAY_INSERT JSON_ARRAY_LENGTH JSON_EACH JSON_ERROR_POSITION
        JSON_EXTRACT JSON_GROUP_ARRAY JSON_GROUP_OBJECT JSON_INSERT JSON_OBJECT JSON_PATCH JSON_PRETTY JSON_QUOTE JSON_REMOVE JSON_REPLACE
        JSON_SET JSON_TREE JSON_TYPE JSON_VALID JULIANDAY LAG LAST_INSERT_ROWID LAST_VALUE LEAD LENGTH LIKE LIKELIHOOD LIKELY LN
        LOAD_EXTENSION LOG LOG10 LOG2 LOWER LTRIM MAX MEDIAN MIN MOD NTH_VALUE NTILE NULLIF OCTET_LENGTH PERCENTILE PERCENTILE_CONT
        PERCENTILE_DISC PERCENT_RANK PI POW POWER PRINTF QUOTE RADIANS RAISE RANDOM RANDOMBLOB RANK REPLACE ROUND ROW_NUMBER RTRIM SIGN
        SIN SINH SOUNDEX SQLITE_COMPILEOPTION_GET SQLITE_COMPILEOPTION_USED SQLITE_OFFSET SQLITE_SOURCE_ID SQLITE_VERSION SQRT STRFTIME
        STRING_AGG SUBSTR SUBSTRING SUM TAN TANH TIME TIMEDIFF TOTAL TOTAL_CHANGES TRIM TRUNC TYPEOF UNHEX UNICODE UNISTR UNISTR_QUOTE
        UNIXEPOCH UNLIKELY UPPER ZEROBLOB
        """);

    public IList<ISqlSpan> Spans { get; set; } =
    [
        new SqlSpan { Kind = SqlSpanEnum.Comment, Start = "--" },
        new SqlSpan { Kind = SqlSpanEnum.Comment, Start = "/*", End = "*/" },
        new SqlSpan { Kind = SqlSpanEnum.Text, Start = "'", End = "'", IsEndEscapedByDoubling = true },
        new SqlSpan { Kind = SqlSpanEnum.Text, Start = "X'", End = "'", IsEndEscapedByDoubling = true },
        new SqlSpan { Kind = SqlSpanEnum.Name, Start = "[", End = "]" },
        new SqlSpan { Kind = SqlSpanEnum.Name, Start = "\"", End = "\"", IsEndEscapedByDoubling = true },
        new SqlSpan { Kind = SqlSpanEnum.Name, Start = "`", End = "`", IsEndEscapedByDoubling = true }
    ];

    public string VariablePrefixes { get; set; } = "?:@$";

    public string NameCharacters { get; set; } = "_$";

    // Not available for this dialect yet.
    public IList<ISqlError>? Check(string script) => null;

    public string? WriteMigration(IMigration migration) => new MigrationWriter(migration).Write();

    public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => TableCreationWriter.Write(table);

    // The only schema is the file itself.
    public string? WriteFirstRowsQuery(string schemaName, string name, int rowCount) => $"SELECT * FROM {SqlText.Quote(schemaName)}.{SqlText.Quote(name)} LIMIT {rowCount};";

    public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);

    private static IList<string> GetWords(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
