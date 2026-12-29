using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Comparison;

/// <summary>
/// Compares two structures in their common form. It never takes something that was not read for something missing or identical.
/// </summary>
internal class StructureComparer(IDatabaseStructure reference, IDatabaseStructure compared, SqlTextNormalizer normalizer)
{
    private static string OldAnalysisReason { get; set; } = "The saved analysis is older than this feature. Analyze the database again.";

    // These parts were already read before the readings were saved. What was not found may still have been hidden.
    private static IList<StructureKindEnum> OldParts { get; set; } =
        [StructureKindEnum.Tables, StructureKindEnum.Views, StructureKindEnum.StoredProcedures, StructureKindEnum.Functions];

    private IList<IDifference> Differences { get; set; } = [];

    internal IDatabaseComparison Compare()
    {
        CompareElements(null, new StructureConverter(reference).Convert(), new StructureConverter(compared).Convert());
        return new DatabaseComparison
        {
            Reference = reference,
            Compared = compared,
            Differences = Differences,
            UnreadParts = CompareReadings(),
            IsReferenceOutdated = IsOutdated(reference),
            IsComparedOutdated = IsOutdated(compared)
        };
    }

    #region Readings

    // An analysis answers for each part that it knows, even when it cannot read it. The part without an answer came later.
    private static bool IsOutdated(IDatabaseStructure structure) => Enum.GetValues<StructureKindEnum>().Any(part => !structure.Readings.ContainsKey(part));

    private static (ReadingStateEnum State, string? Reason) GetReading(IDatabaseStructure structure, StructureKindEnum part) =>
        structure.Readings.TryGetValue(part, out var reading) ? (reading.State, reading.Reason)
            : (OldParts.Contains(part) ? ReadingStateEnum.Partial : ReadingStateEnum.NotRead, OldAnalysisReason);

    // Each specific kind has its own reading. A kind is absent when the analysis did not know it.
    private static (ReadingStateEnum State, string? Reason) GetSpecificReading(IDatabaseStructure structure, string kind)
    {
        if (structure.SpecificKinds.FirstOrDefault(item => item.Name == kind) is { } found)
            return (found.Reading.State, found.Reading.Reason);

        var reading = GetReading(structure, StructureKindEnum.SpecificObjects);
        return reading.State == ReadingStateEnum.NotRead ? reading : (ReadingStateEnum.NotRead, OldAnalysisReason);
    }

    private static (ReadingStateEnum State, string? Reason) GetReading(IDatabaseStructure structure, ComparableElement element) =>
        element.Part == StructureKindEnum.SpecificObjects ? GetSpecificReading(structure, element.Kind) : GetReading(structure, element.Part);

    private IList<IDifference> CompareReadings()
    {
        var parts = Enum.GetValues<StructureKindEnum>().Select(part => CompareReadings(GetText(part), GetReading(reference, part), GetReading(compared, part)));

        // When an analysis did not read any specific kind, one line tells it for all of them.
        var hasSpecificKinds = new[] { reference, compared }.All(structure => GetReading(structure, StructureKindEnum.SpecificObjects).State != ReadingStateEnum.NotRead);
        var kinds = hasSpecificKinds ? reference.SpecificKinds.Concat(compared.SpecificKinds).DistinctBy(kind => kind.Name) : [];
        return parts
            .Concat(kinds.Select(kind => CompareReadings(kind.PluralName, GetSpecificReading(reference, kind.Name), GetSpecificReading(compared, kind.Name))))
            .OfType<IDifference>().ToList();
    }

    private static Difference? CompareReadings(string name, (ReadingStateEnum State, string? Reason) first, (ReadingStateEnum State, string? Reason) second)
    {
        if (first.State == ReadingStateEnum.Complete && second.State == ReadingStateEnum.Complete)
            return null;

        return new Difference
        {
            Kind = "Analysis",
            Name = name,
            State = DifferenceEnum.NotComparable,
            Reason = "At least one analysis did not read all of them. Differences may be missing here.",
            Properties = [new PropertyDifference { Name = "Reading", ReferenceValue = GetText(first), ComparedValue = GetText(second), State = PropertyStateEnum.Unknown }]
        };
    }

    private static string GetText((ReadingStateEnum State, string? Reason) reading) => reading.State switch
    {
        ReadingStateEnum.Complete => "Complete",
        ReadingStateEnum.Partial => $"Partly read. {reading.Reason}".TrimEnd(),
        _ => $"Not read. {reading.Reason}".TrimEnd()
    };

    private static string GetText(StructureKindEnum part) => part switch
    {
        StructureKindEnum.StoredProcedures => "Stored procedures",
        StructureKindEnum.ColumnDefaults => "Default values",
        StructureKindEnum.ComputedColumns => "Computed fields",
        StructureKindEnum.AutoIncrements => "Auto-increment fields",
        StructureKindEnum.ForeignKeyRules => "ON DELETE and ON UPDATE",
        StructureKindEnum.UniqueConstraints => "Unique constraints",
        StructureKindEnum.CheckConstraints => "Check constraints",
        StructureKindEnum.SpecificObjects => "Other objects of this type of database",
        StructureKindEnum.SpecificProperties => "Other details of the tables and of their fields, keys and indexes",
        _ => part.ToString()
    };

    #endregion

    #region Objects

    /// <returns>The pairs of matching elements, in the order of the reference.</returns>
    private IList<(ComparableElement Reference, ComparableElement Compared)> CompareElements((ComparableElement Reference, ComparableElement Compared)? owner,
        IList<ComparableElement> first, IList<ComparableElement> second)
    {
        var matches = Match(first, second);
        var matched = matches.Values.ToHashSet();

        // The order of the kinds is the one of the conversion.
        var kinds = first.Concat(second).Select(element => element.Kind).Distinct().ToList();
        var elements = first.Select(element => (Element: element, Other: matches.GetValueOrDefault(element), State: DifferenceEnum.OnlyInReference))
            .Concat(second.Where(element => !matched.Contains(element)).Select(element => (Element: element, Other: (ComparableElement?)null, State: DifferenceEnum.OnlyInCompared)))
            .OrderBy(item => item.Element.Part)
            .ThenBy(item => item.Element.Part == StructureKindEnum.SpecificObjects ? kinds.IndexOf(item.Element.Kind) : 0)
            .ThenBy(item => item.Element.SchemaName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => kinds.IndexOf(item.Element.Kind))
            .ThenBy(item => item.Element.Kind == StructureConverter.ColumnKind ? "" : item.Element.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var (element, other, state) in elements)
        {
            if (other is not null)
                ComparePair(owner, element, other);
            else
                AddMissing(owner, element, state);
        }

        return matches.Select(match => (match.Key, match.Value)).ToList();
    }

    // First by name, then by content for the objects whose name means nothing in at least one of the databases.
    private Dictionary<ComparableElement, ComparableElement> Match(IList<ComparableElement> first, IList<ComparableElement> second)
    {
        var matches = new Dictionary<ComparableElement, ComparableElement>();
        var names = second.Where(element => element.HasOwnName).GroupBy(element => (element.Kind, element.SchemaName, element.Name))
            .ToDictionary(group => group.Key, group => new Queue<ComparableElement>(group));
        foreach (var element in first.Where(element => element.HasOwnName))
        {
            if (names.TryGetValue((element.Kind, element.SchemaName, element.Name), out var found) && found.TryDequeue(out var other))
                matches.Add(element, other);
        }

        var matched = matches.Values.ToHashSet();
        var contents = second.Where(element => element.Content is not null && !matched.Contains(element))
            .GroupBy(GetContent).ToDictionary(group => group.Key, group => group.ToList());
        foreach (var element in first.Where(element => element.Content is not null && !matches.ContainsKey(element)))
        {
            if (!contents.TryGetValue(GetContent(element), out var candidates)
                || candidates.FirstOrDefault(candidate => !(element.HasOwnName && candidate.HasOwnName)) is not { } other)
                continue;

            matches.Add(element, other);
            candidates.Remove(other);
        }
        return matches;
    }

    private (string, string) GetContent(ComparableElement element) => (element.Kind, normalizer.Normalize(element.Content!));

    private void AddMissing((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement element, DifferenceEnum state)
    {
        var other = GetReading(state == DifferenceEnum.OnlyInReference ? compared : reference, element);

        // The unread part itself is already in the result. One more line for each object would tell nothing.
        if (other.State == ReadingStateEnum.NotRead)
            return;

        var reason = other.State == ReadingStateEnum.Partial ? $"It was not found in the other database, but the analysis may have missed it there. {other.Reason}".TrimEnd()
            : !element.HasOwnName && element.Content is null ? "It has no name of its own and its content was not read, so it cannot be recognized in the other database."
            : null;
        var properties = element.Properties
            .Concat(element.Children.Select(child => new ComparableProperty { Name = child.Name == child.Kind ? child.Kind : $"{child.Kind} {child.Name}", Value = child.Summary }))
            .Select(property => state == DifferenceEnum.OnlyInReference ? CompareProperty(property, null) : CompareProperty(null, property))
            .ToList();
        var (first, second) = state == DifferenceEnum.OnlyInReference ? (element, (ComparableElement?)null) : (null, element);
        Add(owner, first, second, reason is null ? state : DifferenceEnum.NotComparable, reason, properties, false);
    }

    private void ComparePair((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement first, ComparableElement second)
    {
        var others = second.Properties.GroupBy(property => property.Name).ToDictionary(group => group.Key, group => group.First());
        var names = first.Properties.Select(property => property.Name).ToHashSet();
        var pairs = first.Properties.Select(property => (Reference: (ComparableProperty?)property, Compared: others.GetValueOrDefault(property.Name)))
            .Concat(second.Properties.Where(property => !names.Contains(property.Name)).Select(property => (Reference: (ComparableProperty?)null, Compared: (ComparableProperty?)property)))
            .ToList();
        var properties = pairs.Select(pair => CompareProperty(pair.Reference ?? CreateAbsent(pair.Compared!), pair.Compared ?? CreateAbsent(pair.Reference!))).ToList();

        // The table comes before its own objects, but the order of its columns is known only after them.
        var position = Differences.Count;
        var children = CompareElements((first, second), first.Children, second.Children);
        var hasOtherOrder = AddOrder(first, second, children, properties);

        var different = pairs.Zip(properties).Where(item => item.Second.State == PropertyStateEnum.Different).ToList();
        if (different.Count > 0 || hasOtherOrder)
        {
            var isMinor = different.All(item => item.First.Reference?.IsMinor == true || item.First.Compared?.IsMinor == true);
            Add(owner, first, second, DifferenceEnum.Different, null, properties, isMinor, position);
        }
        else if (pairs.Any(pair => pair.Reference?.IsUnreadable == true || pair.Compared?.IsUnreadable == true))
        {
            Add(owner, first, second, DifferenceEnum.NotComparable, "At least one database does not give all its content.", properties, false, position);
        }
    }

    // Without its part, nobody would know that the analysis did not look for this property.
    private static ComparableProperty CreateAbsent(ComparableProperty other) => new() { Name = other.Name, Part = other.Part };

    // Only the columns of both tables count. A new column in the middle does not move the next ones.
    private static bool AddOrder(ComparableElement first, ComparableElement second,
        IList<(ComparableElement Reference, ComparableElement Compared)> children, List<IPropertyDifference> properties)
    {
        var columns = children.Where(pair => pair.Reference.Kind == StructureConverter.ColumnKind).ToList();
        var positions = columns.OrderBy(pair => first.Children.IndexOf(pair.Reference)).Select(pair => second.Children.IndexOf(pair.Compared)).ToList();
        if (positions.SequenceEqual(positions.Order()))
            return false;

        string GetOrder(ComparableElement table) =>
            string.Join(", ", table.Children.Where(child => child.Kind == StructureConverter.ColumnKind).Select(child => child.Name));
        properties.Add(new PropertyDifference { Name = "Field order", ReferenceValue = GetOrder(first), ComparedValue = GetOrder(second), State = PropertyStateEnum.Different });
        return true;
    }

    // The names of the reference are shown when the object is in both databases.
    private void Add((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement? first, ComparableElement? second,
        DifferenceEnum state, string? reason, IList<IPropertyDifference> properties, bool isMinor, int? position = null)
    {
        var element = (first ?? second)!;
        Differences.Insert(position ?? Differences.Count, new Difference
        {
            Kind = element.Kind,
            GroupName = (owner?.Reference ?? element).PluralKind,
            SchemaName = owner?.Reference.SchemaName ?? element.SchemaName,
            OwnerKind = owner?.Reference.Kind,
            OwnerName = owner?.Reference.Name,
            Name = element.Name,
            State = state,
            Reason = reason,
            IsMinor = isMinor,
            Properties = properties,
            ReferenceObject = first?.Source,
            ComparedObject = second?.Source,
            ReferenceOwner = owner?.Reference.Source,
            ComparedOwner = owner?.Compared.Source
        });
    }

    #endregion

    private IPropertyDifference CompareProperty(ComparableProperty? first, ComparableProperty? second)
    {
        var property = (first ?? second)!;
        var (isFirstRead, isSecondRead) = (IsRead(first, reference), IsRead(second, compared));
        return new PropertyDifference
        {
            Name = property.Name,
            ReferenceValue = first?.Value,
            ComparedValue = second?.Value,
            IsReferenceRead = isFirstRead,
            IsComparedRead = isSecondRead,
            IsText = property.IsText,
            State = !isFirstRead || !isSecondRead ? PropertyStateEnum.Unknown
                : AreEqual(first?.Value, second?.Value, property.IsSql) ? PropertyStateEnum.Same
                : PropertyStateEnum.Different
        };
    }

    // Without value, a part that was not completely read may have hidden it.
    private static bool IsRead(ComparableProperty? property, IDatabaseStructure structure) => property is null
        || (!property.IsUnreadable && (property.Value is not null || property.Part is not { } part || GetReading(structure, part).State == ReadingStateEnum.Complete));

    private bool AreEqual(string? first, string? second, bool isSql) =>
        first == second || (isSql && first is not null && second is not null && normalizer.Normalize(first) == normalizer.Normalize(second));
}
