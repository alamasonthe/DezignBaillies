using System.Globalization;

namespace SqlServer.Migrations;

/// <summary>Tells whether every value of a type can become a value of another one without any loss.</summary>
internal static class TypeComparer
{
    // How many digits before the decimal point each integer type needs.
    private static IDictionary<string, int> IntegerDigits { get; set; } = new Dictionary<string, int> { ["bit"] = 1, ["tinyint"] = 3, ["smallint"] = 5, ["int"] = 10, ["bigint"] = 19 };

    private static IList<string> CharacterTypes { get; set; } = ["char", "varchar", "nchar", "nvarchar"];

    internal static bool IsLossless(string oldType, string newType)
    {
        if (string.Equals(oldType, newType, StringComparison.OrdinalIgnoreCase))
            return true;

        var (oldName, oldSizes) = Read(oldType);
        var (newName, newSizes) = Read(newType);
        if (CharacterTypes.Contains(oldName) && CharacterTypes.Contains(newName))
            return IsLongEnough(oldSizes, newSizes) && (newName[0] == 'n' || oldName[0] != 'n');

        if (IntegerDigits.TryGetValue(oldName, out var digits))
            return IntegerDigits.TryGetValue(newName, out var newDigits) ? newDigits > digits
                : newName is "decimal" or "numeric" && newSizes is [var precision, var scale] && precision - scale >= digits;

        return (oldName, newName) switch
        {
            ("binary" or "varbinary", "varbinary") => IsLongEnough(oldSizes, newSizes),
            ("decimal" or "numeric", "decimal" or "numeric") => oldSizes is [var precision, var scale] && newSizes is [var newPrecision, var newScale]
                && newScale >= scale && newPrecision - newScale >= precision - scale,
            ("datetime2", "datetime2") or ("datetimeoffset", "datetimeoffset") or ("time", "time") or ("datetime2", "datetimeoffset") => IsLongEnough(oldSizes, newSizes),
            ("date", "datetime2" or "datetimeoffset") or ("smalldatetime", "datetime" or "datetime2") => true,
            ("smallmoney", "money") or ("real", "float") => true,
            _ => false
        };
    }

    internal static string GetBaseName(string type) => Read(type).Name;

    private static bool IsLongEnough(int[] oldSizes, int[] newSizes) => oldSizes is [var oldSize] && newSizes is [var newSize] && newSize >= oldSize;

    private static (string Name, int[] Sizes) Read(string type)
    {
        var start = type.IndexOf('(');
        if (start < 0 || !type.EndsWith(')'))
            return (type.ToLowerInvariant(), []);

        var sizes = type[(start + 1)..^1].Split(',')
            .Select(size => size == "max" ? int.MaxValue : int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0);
        return (type[..start].ToLowerInvariant(), sizes.ToArray());
    }
}
