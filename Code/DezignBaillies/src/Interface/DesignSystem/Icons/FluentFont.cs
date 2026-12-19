using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace DesignSystem.Icons;

// Limited to the two bundled Fluent fonts: Unicode cmap 12, long loca and simple glyf contours.
internal class FluentFont
{
    private byte[] _data;
    private int _groups;
    private int _locations;
    private int _glyphs;
    private int _em;
    public Dictionary<string, int> CodePoints { get; set; }

    public FluentFont(string variant)
    {
        Stream Open(string extension)
        {
            var name = $"DesignSystem.Icons.FluentSystemIcons-{variant}.{extension}";
            return typeof(FluentFont).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException($"Missing icon resource '{name}'.");
        }

        using var map = Open("json");
        CodePoints = JsonSerializer.Deserialize<Dictionary<string, int>>(map)
            ?? throw new InvalidDataException("Invalid icon map.");
        using var font = Open("ttf");
        _data = new byte[font.Length];
        font.ReadExactly(_data);

        var tables = new Dictionary<string, int>();
        for (int i = 0, record = 12; i < U16(4); i++, record += 16)
            tables[Encoding.ASCII.GetString(_data, record, 4)] = U32(record + 8);

        _em = U16(tables["head"] + 18);
        if (U16(tables["head"] + 50) != 1)
            throw new InvalidDataException("Expected long glyph offsets.");
        _locations = tables["loca"];
        _glyphs = tables["glyf"];
        var cmap = tables["cmap"];
        var unicode = Enumerable.Range(0, U16(cmap + 2))
            .Select(i => cmap + U32(cmap + 8 + i * 8))
            .First(offset => U16(offset) == 12);
        _groups = unicode + 16;
    }

    private int U16(int offset) => BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(offset));
    private int U32(int offset) => checked((int)BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(offset)));

    private int GlyphIndex(int codePoint)
    {
        var low = 0;
        var high = U32(_groups - 4) - 1;
        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            var group = _groups + mid * 12;
            var first = U32(group);
            if (codePoint < first)
                high = mid - 1;
            else if (codePoint > U32(group + 4))
                low = mid + 1;
            else
                return U32(group + 8) + codePoint - first;
        }
        throw new InvalidDataException($"Missing glyph U+{codePoint:X}.");
    }

    public VectorIcon Extract(string name, int codePoint)
    {
        var location = _locations + GlyphIndex(codePoint) * 4;
        var glyph = _glyphs + U32(location);
        var count = (short)U16(glyph);
        if (count <= 0 || U32(location) == U32(location + 4))
            throw new InvalidDataException($"Expected simple contours for '{name}'.");

        var ends = Enumerable.Range(0, count).Select(i => U16(glyph + 10 + i * 2)).ToArray();
        var cursor = glyph + 10 + count * 2;
        cursor += 2 + U16(cursor); // Skip hinting instructions.
        var flags = new byte[ends[^1] + 1];
        for (int index = 0; index < flags.Length;)
        {
            var flag = _data[cursor++];
            var repeat = (flag & 8) == 0 ? 1 : _data[cursor++] + 1;
            Array.Fill(flags, flag, index, repeat);
            index += repeat;
        }

        var x = ReadCoordinates(flags, ref cursor, 2, 16);
        var y = ReadCoordinates(flags, ref cursor, 4, 32);
        var path = new StringBuilder();
        var start = 0;
        foreach (var end in ends)
        {
            var points = new List<(double X, double Y, bool OnCurve)>();
            for (var i = start; i <= end; i++)
            {
                var j = i == end ? start : i + 1;
                // The Fluent em square has its baseline at the bottom. SVG and WPF use a downward Y axis.
                points.Add((x[i], _em - y[i], (flags[i] & 1) != 0));
                if (((flags[i] | flags[j]) & 1) == 0)
                    points.Add(((x[i] + x[j]) / 2.0, _em - (y[i] + y[j]) / 2.0, true));
            }
            AppendContour(path, points);
            start = end + 1;
        }
        return new VectorIcon { Name = name, Width = _em, Height = _em, PathData = path.ToString() };
    }

    private int[] ReadCoordinates(byte[] flags, ref int cursor, int shortMask, int sameOrPositiveMask)
    {
        var values = new int[flags.Length];
        var value = 0;
        for (var i = 0; i < flags.Length; i++)
        {
            var sameOrPositive = (flags[i] & sameOrPositiveMask) != 0;
            if ((flags[i] & shortMask) != 0)
                value += (sameOrPositive ? 1 : -1) * _data[cursor++];
            else if (!sameOrPositive)
            {
                value += (short)U16(cursor);
                cursor += 2;
            }
            values[i] = value;
        }
        return values;
    }

    private static void AppendContour(StringBuilder path, List<(double X, double Y, bool OnCurve)> points)
    {
        var start = points.FindIndex(point => point.OnCurve);
        var first = points[start];
        path.Append(CultureInfo.InvariantCulture, $"M{first.X} {first.Y}");
        var i = 1;
        while (i < points.Count)
        {
            var point = points[(start + i++) % points.Count];
            if (point.OnCurve)
                path.Append(CultureInfo.InvariantCulture, $"L{point.X} {point.Y}");
            else
            {
                var end = points[(start + i++) % points.Count];
                path.Append(CultureInfo.InvariantCulture, $"Q{point.X} {point.Y} {end.X} {end.Y}");
            }
        }
        path.Append('Z');
    }
}
