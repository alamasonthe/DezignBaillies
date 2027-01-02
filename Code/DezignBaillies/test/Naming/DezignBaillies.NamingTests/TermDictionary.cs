using System.Text.RegularExpressions;

namespace Naming;

/// <summary>The validated terms. A name follows the semantic rule when it contains only these terms, in the singular or in the plural.</summary>
internal partial class TermDictionary
{
    public IList<string> Terms { get; set; } = [];

    internal static TermDictionary Load(string path) => new()
    {
        Terms = File.ReadLines(path).Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith('#')).ToList()
    };

    /// <returns>The words of the name that belong to no validated term.</returns>
    internal IList<string> FindUnknownWords(string name)
    {
        var words = Words().Matches(name).Select(match => match.Value).ToList();
        var unknown = new List<string>();
        var position = 0;
        while (position < words.Count)
        {
            // The longest term first: "DatabaseObjectType" is one term, not "DatabaseObject" followed by an unknown word.
            var length = Enumerable.Range(1, words.Count - position).Reverse()
                .FirstOrDefault(count => IsTerm(string.Concat(words.Skip(position).Take(count))));
            if (length == 0)
                unknown.Add(words[position]);
            position += Math.Max(length, 1);
        }

        return unknown;
    }

    private bool IsTerm(string text) => Terms.Any(term => text == term || text == GetPlural(term));

    private static string GetPlural(string term) => term.EndsWith('y') ? $"{term[..^1]}ies" : $"{term}s";

    [GeneratedRegex("[A-Z]+(?=[A-Z][a-z])|[A-Z]?[a-z]+|[A-Z]+|[0-9]+")]
    private static partial Regex Words();
}
