using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

/// <summary>
/// Compares two structures in their common form. It never takes something that was not read for something missing or identical.
/// </summary>
internal class StructureComparer(IDatabaseStructure reference, IDatabaseStructure compared, SqlTextNormalizer normalizer)
{
    // These parts were already read before the readings were saved. What was not found may still have been hidden.
    private static IList<StructureKindEnum> OldParts { get; set; } =
        [StructureKindEnum.Tables, StructureKindEnum.Views, StructureKindEnum.Procedures, StructureKindEnum.Functions];

    private IList<IDatabaseObjectDifference> Differences { get; set; } = [];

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

    // The list of the unread parts is missing only when an older version saved the analysis.
    private static bool IsOutdated(IDatabaseStructure structure) => structure.UnreadParts is null;

    // The first analyses had no reading. The application then only knows that they looked for the oldest parts.
    private static (ReadingStateEnum State, string? Reason, bool IsOutdated) GetReading(IDatabaseStructure structure, StructureKindEnum part) =>
        structure.UnreadParts is not { } parts ? (OldParts.Contains(part) ? ReadingStateEnum.Partial : ReadingStateEnum.NotRead, null, true)
            : parts.FirstOrDefault(item => item.Part == part) is { } unread ? (unread.State, unread.Reason, false)
            : (ReadingStateEnum.Complete, null, false);

    // Each type of specific objects has its own reading. It is absent when the analysis did not know this type.
    private static (ReadingStateEnum State, string? Reason, bool IsOutdated) GetReading(IDatabaseStructure structure, string specificDatabaseObjectType)
    {
        if (structure.SpecificDatabaseObjectReadings.FirstOrDefault(item => item.SpecificDatabaseObjectType == specificDatabaseObjectType) is { } found)
            return (found.State, found.Reason, false);

        var all = GetReading(structure, StructureKindEnum.SpecificDatabaseObjects);
        return all.State == ReadingStateEnum.NotRead ? all : (ReadingStateEnum.NotRead, null, true);
    }

    private static (ReadingStateEnum State, string? Reason, bool IsOutdated) GetReading(IDatabaseStructure structure, ComparableElement element) =>
        element.SpecificDatabaseObjectType is { } type ? GetReading(structure, type) : GetReading(structure, element.Part);

    private IList<IUnreadPart> CompareReadings()
    {
        var parts = Enum.GetValues<StructureKindEnum>().Select(part => CompareReadings(part, null, GetReading(reference, part), GetReading(compared, part)));

        // When an analysis did not read any specific object, one line tells it for all of them.
        var hasSpecificObjects = new[] { reference, compared }.All(structure => GetReading(structure, StructureKindEnum.SpecificDatabaseObjects).State != ReadingStateEnum.NotRead);
        var readings = hasSpecificObjects
            ? reference.SpecificDatabaseObjectReadings.Concat(compared.SpecificDatabaseObjectReadings).DistinctBy(reading => reading.SpecificDatabaseObjectType) : [];
        return parts
            .Concat(readings.Select(reading => CompareReadings(StructureKindEnum.SpecificDatabaseObjects, reading,
                GetReading(reference, reading.SpecificDatabaseObjectType), GetReading(compared, reading.SpecificDatabaseObjectType))))
            .Where(part => part.ReferenceState != ReadingStateEnum.Complete || part.ComparedState != ReadingStateEnum.Complete).ToList();
    }

    private static IUnreadPart CompareReadings(StructureKindEnum part, ISpecificDatabaseObjectReading? specific, (ReadingStateEnum State, string? Reason, bool IsOutdated) first, (ReadingStateEnum State, string? Reason, bool IsOutdated) second) =>
        new UnreadPart
        {
            Part = part,
            SpecificDatabaseObjectType = specific?.SpecificDatabaseObjectType,
            SpecificDatabaseObjectTypePluralName = specific?.SpecificDatabaseObjectTypePluralName,
            ReferenceState = first.State,
            ReferenceReason = first.Reason,
            ComparedState = second.State,
            ComparedReason = second.Reason,
            IsReferenceOutdated = first.IsOutdated,
            IsComparedOutdated = second.IsOutdated
        };

    #endregion

    #region Objects

    /// <returns>The pairs of matching elements, in the order of the reference.</returns>
    private IList<(ComparableElement Reference, ComparableElement Compared)> CompareElements((ComparableElement Reference, ComparableElement Compared)? owner,
        IList<ComparableElement> first, IList<ComparableElement> second)
    {
        var matches = Match(first, second);
        var matched = matches.Values.ToHashSet();

        // The order of the types is the one of the conversion.
        var types = first.Concat(second).Select(element => element.Type).Distinct().ToList();
        var elements = first.Select(element => (Element: element, Other: matches.GetValueOrDefault(element), State: DifferenceEnum.OnlyInReference))
            .Concat(second.Where(element => !matched.Contains(element)).Select(element => (Element: element, Other: (ComparableElement?)null, State: DifferenceEnum.OnlyInCompared)))
            .OrderBy(item => item.Element.Part)
            .ThenBy(item => item.Element.Part == StructureKindEnum.SpecificDatabaseObjects ? types.IndexOf(item.Element.Type) : 0)
            .ThenBy(item => item.Element.SchemaName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => types.IndexOf(item.Element.Type))
            .ThenBy(item => item.Element.DatabaseObjectType == DatabaseObjectTypeEnum.Column ? "" : item.Element.Name ?? item.Element.Content, StringComparer.OrdinalIgnoreCase);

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
        var names = second.Where(element => element.HasOwnName).GroupBy(element => (element.Type, element.SchemaName, element.Name))
            .ToDictionary(group => group.Key, group => new Queue<ComparableElement>(group));
        foreach (var element in first.Where(element => element.HasOwnName))
        {
            if (names.TryGetValue((element.Type, element.SchemaName, element.Name), out var found) && found.TryDequeue(out var other))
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

    private ((DatabaseObjectTypeEnum, string?), string) GetContent(ComparableElement element) => (element.Type, normalizer.Normalize(element.Content!));

    private void AddMissing((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement element, DifferenceEnum state)
    {
        var (readingState, reason, isOutdated) = GetReading(state == DifferenceEnum.OnlyInReference ? compared : reference, element);

        // The unread part itself is already in the result. One more line for each object would tell nothing.
        if (readingState == ReadingStateEnum.NotRead)
            return;

        ObstacleEnum? obstacle = readingState == ReadingStateEnum.Partial ? isOutdated ? ObstacleEnum.OutdatedAnalysis : ObstacleEnum.PartialReading
            : !element.HasOwnName && element.Content is null ? ObstacleEnum.UnknownIdentity
            : null;
        var isReference = state == DifferenceEnum.OnlyInReference;
        var difference = CreateDifference(owner, isReference ? element : null, isReference ? null : element, obstacle is null ? state : DifferenceEnum.NotComparable);
        difference.Obstacle = obstacle;
        difference.ReadingReason = obstacle == ObstacleEnum.PartialReading ? reason : null;
        difference.Properties = element.Properties.Select(property => isReference ? CompareProperty(property, null) : CompareProperty(null, property)).ToList();
        difference.Parts = element.Children.Select(child => CreatePart(difference, child, isReference)).ToList();
        Differences.Add(difference);
    }

    private static IDatabaseObjectDifference CreatePart(DatabaseObjectDifference owner, ComparableElement part, bool isReference) => new DatabaseObjectDifference
    {
        DatabaseObjectType = part.DatabaseObjectType,
        SpecificDatabaseObjectType = part.SpecificDatabaseObjectType,
        SpecificDatabaseObjectTypePluralName = part.SpecificDatabaseObjectTypePluralName,
        SchemaName = owner.SchemaName,
        OwnerType = owner.DatabaseObjectType,
        OwnerName = owner.Name,
        Name = part.Name ?? "",
        State = owner.State,
        ReferenceObject = isReference ? part.Source : null,
        ComparedObject = isReference ? null : part.Source,
        ReferenceOwner = owner.ReferenceObject,
        ComparedOwner = owner.ComparedObject
    };

    private void ComparePair((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement first, ComparableElement second)
    {
        var others = second.Properties.GroupBy(property => property.Key).ToDictionary(group => group.Key, group => group.First());
        var keys = first.Properties.Select(property => property.Key).ToHashSet();
        var pairs = first.Properties.Select(property => (Reference: (ComparableProperty?)property, Compared: others.GetValueOrDefault(property.Key)))
            .Concat(second.Properties.Where(property => !keys.Contains(property.Key)).Select(property => (Reference: (ComparableProperty?)null, Compared: (ComparableProperty?)property)))
            .ToList();
        var properties = pairs.Select(pair => CompareProperty(pair.Reference ?? CreateAbsent(pair.Compared!), pair.Compared ?? CreateAbsent(pair.Reference!))).ToList();

        // The table comes before its own objects, but the order of its columns is known only after them.
        var position = Differences.Count;
        var children = CompareElements((first, second), first.Children, second.Children);
        var hasOtherOrder = HasOtherOrder(first, second, children);
        if (hasOtherOrder)
            properties.Add(new PropertyDifference { Property = ComparedPropertyEnum.ColumnOrder, State = PropertyStateEnum.Different });

        var different = pairs.Zip(properties).Where(item => item.Second.State == PropertyStateEnum.Different).ToList();
        var isUnreadable = pairs.Any(pair => pair.Reference?.IsUnreadable == true || pair.Compared?.IsUnreadable == true);
        if (different.Count == 0 && !hasOtherOrder && !isUnreadable)
            return;

        var isDifferent = different.Count > 0 || hasOtherOrder;
        var difference = CreateDifference(owner, first, second, isDifferent ? DifferenceEnum.Different : DifferenceEnum.NotComparable);
        difference.Obstacle = isDifferent ? null : ObstacleEnum.UnreadableContent;
        difference.IsMinor = isDifferent && different.All(item => item.First.Reference?.IsMinor == true || item.First.Compared?.IsMinor == true);
        difference.Properties = properties;
        Differences.Insert(position, difference);
    }

    // Without its part, nobody would know that the analysis did not look for this property.
    private static ComparableProperty CreateAbsent(ComparableProperty other) => new() { Property = other.Property, ItemName = other.ItemName, Part = other.Part };

    // Only the columns of both tables count. A new column in the middle does not move the next ones.
    private static bool HasOtherOrder(ComparableElement first, ComparableElement second, IList<(ComparableElement Reference, ComparableElement Compared)> children)
    {
        var columns = children.Where(pair => pair.Reference.DatabaseObjectType == DatabaseObjectTypeEnum.Column);
        var positions = columns.OrderBy(pair => first.Children.IndexOf(pair.Reference)).Select(pair => second.Children.IndexOf(pair.Compared)).ToList();
        return !positions.SequenceEqual(positions.Order());
    }

    // The names of the reference are given when the object is in both databases.
    private static DatabaseObjectDifference CreateDifference((ComparableElement Reference, ComparableElement Compared)? owner, ComparableElement? first, ComparableElement? second, DifferenceEnum state)
    {
        var element = (first ?? second)!;
        return new DatabaseObjectDifference
        {
            DatabaseObjectType = element.DatabaseObjectType,
            SpecificDatabaseObjectType = element.SpecificDatabaseObjectType,
            SpecificDatabaseObjectTypePluralName = element.SpecificDatabaseObjectTypePluralName,
            SchemaName = owner?.Reference.SchemaName ?? element.SchemaName,
            OwnerType = owner?.Reference.DatabaseObjectType,
            OwnerName = owner?.Reference.Name,
            Name = element.Name ?? "",
            State = state,
            ReferenceObject = first?.Source,
            ComparedObject = second?.Source,
            ReferenceOwner = owner?.Reference.Source,
            ComparedOwner = owner?.Compared.Source
        };
    }

    #endregion

    private IPropertyDifference CompareProperty(ComparableProperty? first, ComparableProperty? second)
    {
        var property = (first ?? second)!;
        var (isFirstRead, isSecondRead) = (IsRead(first, reference), IsRead(second, compared));
        return new PropertyDifference
        {
            Property = property.Property,
            ReferenceItem = first?.Item,
            ComparedItem = second?.Item,
            IsReferenceRead = isFirstRead,
            IsComparedRead = isSecondRead,
            State = !isFirstRead || !isSecondRead ? PropertyStateEnum.Unknown
                : AreEqual(first?.Value, second?.Value, property.IsSql) ? PropertyStateEnum.Same
                : PropertyStateEnum.Different
        };
    }

    // Without value, a part that was not completely read may have hidden it.
    private static bool IsRead(ComparableProperty? property, IDatabaseStructure structure) => property is null
        || (!property.IsUnreadable && (property.Value is not null || property.Part is not { } part || GetReading(structure, part).State == ReadingStateEnum.Complete));

    private bool AreEqual(object? first, object? second, bool isSql) => Equals(first, second)
        || (isSql && first is string firstText && second is string secondText && normalizer.Normalize(firstText) == normalizer.Normalize(secondText));
}
