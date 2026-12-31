using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Sql;
using ICSharpCode.AvalonEdit.Highlighting;

namespace DezignBaillies.Views.Controls;

/// <summary>Translates the SQL dialect given by a module for the text editor.</summary>
public class SqlHighlighting : IHighlightingDefinition
{
    public SqlHighlighting(ISqlSyntax syntax)
    {
        foreach (var span in syntax.Spans)
        {
            var created = CreateSpan(span, syntax);
            MainRuleSet.Spans.Add(created);
            if (span.Kind == SqlSpanEnum.Code)
                CodeSpans.Add(created);
        }

        // The first rule wins when several ones match at the same place.
        // A name after a point is never a keyword, and the last rule leaves the other names without color.
        var name = $"[{GetLetters(syntax)}][{GetLetters(syntax)}0-9]*";
        AddRule(null, $@"\.\s*{name}");
        if (syntax.VariablePrefixes.Length > 0)
            AddRule("App.CodeVariable", $"[{Escape(syntax.VariablePrefixes)}][{GetLetters(syntax)}0-9]*");
        AddRule("App.CodeNumber", @"0x[0-9a-f_]*|([0-9][0-9_]*(\.[0-9_]*)?|\.[0-9][0-9_]*)(e[+-]?[0-9]+)?");
        AddWords("App.CodeType", syntax.Functions, syntax, @"(?=\s*\()");
        AddWords("App.CodeType", syntax.Types, syntax);
        AddWords("App.CodeKeyword", syntax.Keywords, syntax);
        AddRule(null, name);

        // The end of a code span would otherwise start the same span again.
        foreach (var span in CodeSpans)
        {
            foreach (var rule in MainRuleSet.Rules)
                span.RuleSet.Rules.Add(rule);
            foreach (var inner in MainRuleSet.Spans.Except(CodeSpans))
                span.RuleSet.Spans.Add(inner);
        }
    }

    private IList<HighlightingSpan> CodeSpans { get; set; } = [];

    public string Name => "SQL";

    public HighlightingRuleSet MainRuleSet { get; set; } = new();

    public IEnumerable<HighlightingColor> NamedHighlightingColors => [];

    public IDictionary<string, string> Properties { get; set; } = new Dictionary<string, string>();

    public HighlightingColor? GetNamedColor(string name) => null;

    public HighlightingRuleSet? GetNamedRuleSet(string name) => null;

    private static HighlightingSpan CreateSpan(ISqlSpan source, ISqlSyntax syntax)
    {
        // The N of N'text' starts a string only when it is not the end of a name.
        var start = GetDelimiter(source.Start, source);
        if (char.IsLetter(source.Start[0]) || source.IsTagged)
            start = $"(?<![{GetLetters(syntax)}0-9]){start}";
        if (source.IsTagged)
            start = string.Concat(syntax.Spans.Where(span => span.Kind == SqlSpanEnum.Code).Select(span => $"(?!{Regex.Escape(span.End ?? span.Start)})")) + start;

        var span = new HighlightingSpan
        {
            StartExpression = CreateRegex(start),
            EndExpression = CreateRegex(source.End is null ? "$" : GetDelimiter(source.End, source)),
            SpanColor = source.Kind switch
            {
                SqlSpanEnum.Text => CreateColor("App.CodeText"),
                SqlSpanEnum.Comment => CreateColor("App.CodeComment"),
                _ => null
            },
            SpanColorIncludesStart = true,
            SpanColorIncludesEnd = true,
            RuleSet = new HighlightingRuleSet()
        };

        if (source.Kind == SqlSpanEnum.Code)
            span.StartColor = span.EndColor = CreateColor("App.CodeText");
        if (source.IsNested)
            span.RuleSet.Spans.Add(span);
        if (source is { IsEndEscapedByDoubling: true, End: not null })
            AddIgnored(span, Regex.Escape(source.End + source.End));
        if (source.EscapeCharacter is { } escape)
            AddIgnored(span, $"{Escape(escape.ToString())}.");
        return span;
    }

    private static void AddIgnored(HighlightingSpan span, string pattern) => span.RuleSet.Spans.Add(new HighlightingSpan
    {
        StartExpression = CreateRegex(pattern),
        EndExpression = CreateRegex(""),
        RuleSet = new HighlightingRuleSet()
    });

    // Each line is read alone, so the name at the end is not compared with the one at the start.
    private static string GetDelimiter(string text, ISqlSpan source) => source.IsTagged
        ? $"{Regex.Escape(text[..^1])}([\\p{{L}}_][\\p{{L}}_0-9]*)?{Regex.Escape(text[^1..])}"
        : Regex.Escape(text);

    private void AddWords(string resourceKey, IList<string> words, ISqlSyntax syntax, string next = "")
    {
        if (words.Count > 0)
            AddRule(resourceKey, $"({string.Join('|', words.Select(Regex.Escape))})(?![{GetLetters(syntax)}0-9]){next}");
    }

    private void AddRule(string? resourceKey, string pattern) => MainRuleSet.Rules.Add(new HighlightingRule
    {
        Regex = CreateRegex(pattern),
        Color = resourceKey is null ? null : CreateColor(resourceKey)
    });

    private static HighlightingColor CreateColor(string resourceKey) => new() { Name = resourceKey, Foreground = new ThemeBrush(resourceKey) };

    private static string GetLetters(ISqlSyntax syntax) => @"\p{L}" + Escape(syntax.NameCharacters);

    // Every character is escaped, because - ] and ^ have a meaning between brackets.
    private static string Escape(string characters) => string.Concat(characters.Select(character => $"\\u{(int)character:x4}"));

    private static Regex CreateRegex(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);
}
