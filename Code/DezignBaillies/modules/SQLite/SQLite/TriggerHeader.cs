using DezignBaillies.Contracts.Structure;

namespace SQLite;

/// <summary>
/// SQLite only gives the text of a trigger, and it has already checked it. This text always starts with CREATE TRIGGER, a name,
/// an optional moment, then one event. Only these words are read, never the rest of the text.
/// </summary>
internal static class TriggerHeader
{
    // Returns null when these words are not the expected ones.
    internal static (TriggerActionTimingEnum ActionTiming, TriggerEventEnum Event)? Read(string sql)
    {
        var words = SqlWords.Read(sql).Select(word => word.Text).Take(6).ToList();
        if (words.Count < 4 || !Is(words[0], "CREATE") || !Is(words[1], "TRIGGER"))
            return null;

        // Without moment, SQLite uses BEFORE.
        var (actionTiming, position) = words[3].ToUpperInvariant() switch
        {
            "AFTER" => (TriggerActionTimingEnum.After, 4),
            "INSTEAD" => (TriggerActionTimingEnum.InsteadOf, 5),
            "BEFORE" => (TriggerActionTimingEnum.Before, 4),
            _ => (TriggerActionTimingEnum.Before, 3)
        };
        return words.ElementAtOrDefault(position)?.ToUpperInvariant() switch
        {
            "INSERT" => (actionTiming, TriggerEventEnum.Insert),
            "UPDATE" => (actionTiming, TriggerEventEnum.Update),
            "DELETE" => (actionTiming, TriggerEventEnum.Delete),
            _ => null
        };
    }

    private static bool Is(string word, string expected) => string.Equals(word, expected, StringComparison.OrdinalIgnoreCase);
}
