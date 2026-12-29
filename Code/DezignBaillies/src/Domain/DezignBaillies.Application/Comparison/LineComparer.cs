namespace DezignBaillies.Application.Comparison;

/// <summary>Finds the longest list of lines that two texts have in common, in the same order. The other lines are the changes.</summary>
internal static class LineComparer
{
    // A comparison of 5,000 changed lines with 5,000 others. Beyond it, the changed part is one block.
    private static long MaxCells { get; set; } = 25_000_000;

    internal static IList<(string? Reference, string? Compared, bool IsDifferent)> Compare(string[] first, string[] second, Func<string, string> getKey)
    {
        var (firstKeys, secondKeys) = (first.Select(getKey).ToArray(), second.Select(getKey).ToArray());

        // Most of the lines are usually the same at both ends.
        var start = 0;
        while (start < first.Length && start < second.Length && firstKeys[start] == secondKeys[start])
            start++;
        var end = 0;
        while (end < first.Length - start && end < second.Length - start && firstKeys[^(end + 1)] == secondKeys[^(end + 1)])
            end++;

        var result = new List<(string?, string?, bool)>();
        for (var index = 0; index < start; index++)
            result.Add((first[index], second[index], false));

        var (firstPosition, secondPosition) = (start, start);
        foreach (var (firstMatch, secondMatch) in FindCommonLines(firstKeys[start..^end], secondKeys[start..^end]))
        {
            AddChange(result, first[firstPosition..(start + firstMatch)], second[secondPosition..(start + secondMatch)]);
            result.Add((first[start + firstMatch], second[start + secondMatch], false));
            (firstPosition, secondPosition) = (start + firstMatch + 1, start + secondMatch + 1);
        }
        AddChange(result, first[firstPosition..^end], second[secondPosition..^end]);

        for (var index = end; index > 0; index--)
            result.Add((first[^index], second[^index], false));
        return result;
    }

    // The changed lines face each other. The longest side continues alone. An empty line is not a change.
    private static void AddChange(List<(string?, string?, bool)> result, string[] first, string[] second)
    {
        var (firstIndex, secondIndex) = (0, 0);
        while (firstIndex < first.Length || secondIndex < second.Length)
        {
            var (line, otherLine) = (first.ElementAtOrDefault(firstIndex), second.ElementAtOrDefault(secondIndex));
            var (isEmpty, isOtherEmpty) = (line is not null && string.IsNullOrWhiteSpace(line), otherLine is not null && string.IsNullOrWhiteSpace(otherLine));
            if (isEmpty && !isOtherEmpty)
                otherLine = null;
            else if (isOtherEmpty && !isEmpty)
                line = null;

            result.Add((line, otherLine, !isEmpty && !isOtherEmpty));
            firstIndex += line is null ? 0 : 1;
            secondIndex += otherLine is null ? 0 : 1;
        }
    }

    private static List<(int First, int Second)> FindCommonLines(string[] first, string[] second)
    {
        var matches = new List<(int, int)>();
        if ((long)first.Length * second.Length > MaxCells)
            return matches;

        // Length of the longest common list from each pair of lines to the ends.
        var lengths = new int[first.Length + 1, second.Length + 1];
        for (var row = first.Length - 1; row >= 0; row--)
        {
            for (var column = second.Length - 1; column >= 0; column--)
                lengths[row, column] = first[row] == second[column] ? lengths[row + 1, column + 1] + 1 : Math.Max(lengths[row + 1, column], lengths[row, column + 1]);
        }

        var (firstIndex, secondIndex) = (0, 0);
        while (firstIndex < first.Length && secondIndex < second.Length)
        {
            if (first[firstIndex] == second[secondIndex])
                matches.Add((firstIndex++, secondIndex++));
            else if (lengths[firstIndex + 1, secondIndex] >= lengths[firstIndex, secondIndex + 1])
                firstIndex++;
            else
                secondIndex++;
        }
        return matches;
    }
}
