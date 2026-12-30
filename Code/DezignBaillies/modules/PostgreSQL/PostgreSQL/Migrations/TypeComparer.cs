using System.Globalization;

namespace PostgreSQL.Migrations;

/// <summary>Tells what happens to the values when the type of a column changes.</summary>
internal static class TypeComparer
{
    // How many digits before the decimal point each integer type needs.
    private static IDictionary<string, int> IntegerDigits { get; set; } = new Dictionary<string, int> { ["smallint"] = 5, ["integer"] = 10, ["bigint"] = 19 };

    private static IList<string> OtherNumbers { get; set; } = ["numeric", "real", "double precision"];

    private static IList<string> TextTypes { get; set; } = ["text", "character varying", "character"];

    // PostgreSQL converts these types to each other when it saves a value.
    private static IList<string> DateTypes { get; set; } = ["date", "timestamp without time zone", "timestamp with time zone"];

    private static IList<string> JsonTypes { get; set; } = ["json", "jsonb"];

    /// <summary>Tells whether every value of a type can become a value of another one without any loss.</summary>
    internal static bool IsLossless(string oldType, string newType)
    {
        if (oldType == newType)
            return true;

        var (oldName, oldSizes) = Read(oldType);
        var (newName, newSizes) = Read(newType);
        if (oldName == newName && newSizes.Length == 0 && oldName != "character")
            return true;
        if (IntegerDigits.TryGetValue(oldName, out var digits))
            return newName == "text" || (IntegerDigits.TryGetValue(newName, out var newDigits) ? newDigits > digits
                : newName == "numeric" && (newSizes.Length == 0 || (newSizes is [var precision, var scale] && precision - scale >= digits)));

        return (oldName, newName) switch
        {
            ("character varying", "text") or ("real", "double precision") or ("json", "text") or ("uuid", "text") => true,
            ("character varying", "character varying") => oldSizes is [var oldSize] && newSizes is [var newSize] && newSize >= oldSize,
            ("numeric", "numeric") => oldSizes is [var precision, var scale] && newSizes is [var newPrecision, var newScale]
                && newScale >= scale && newPrecision - newScale >= precision - scale,
            _ => false
        };
    }

    /// <summary>Tells whether a foreign key can compare these two types.</summary>
    internal static bool AreComparable(string first, string second)
    {
        var (firstName, secondName) = (Read(first).Name, Read(second).Name);
        return firstName == secondName || AreBoth(name => IntegerDigits.ContainsKey(name) || OtherNumbers.Contains(name)) || AreBoth(name => name is "text" or "character varying");

        bool AreBoth(Func<string, bool> isIn) => isIn(firstName) && isIn(secondName);
    }

    /// <summary>
    /// How to convert the values, or empty when PostgreSQL does it alone. It then refuses a text that is too long, whereas a written conversion would cut it.
    /// </summary>
    internal static string GetConversion(string columnName, string oldType, string newType)
    {
        var (oldName, newName) = (Read(oldType).Name, Read(newType).Name);
        if (oldName == newName || TextTypes.Contains(newName) || (IsNumber(oldName) && IsNumber(newName))
            || (DateTypes.Contains(oldName) && DateTypes.Contains(newName)) || (JsonTypes.Contains(oldName) && JsonTypes.Contains(newName)))
            return "";

        var isDirect = TextTypes.Contains(oldName) || (oldName, newName) is ("integer", "boolean") or ("boolean", "integer");
        return $" USING {SqlText.Quote(columnName)}{(isDirect ? "" : "::text")}::{newType}";
    }

    internal static bool IsInteger(string type) => IntegerDigits.ContainsKey(type);

    private static bool IsNumber(string name) => IntegerDigits.ContainsKey(name) || OtherNumbers.Contains(name);

    // For example "timestamp(3) without time zone", whose size is in the middle.
    private static (string Name, int[] Sizes) Read(string type)
    {
        var (start, end) = (type.IndexOf('('), type.IndexOf(')'));
        if (start < 0 || end < start)
            return (type, []);

        var sizes = type[(start + 1)..end].Split(',').Select(size => int.TryParse(size, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : 0);
        return ($"{type[..start]}{type[(end + 1)..]}", sizes.ToArray());
    }
}
