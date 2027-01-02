using Microsoft.EntityFrameworkCore.ChangeTracking;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

/// <summary>Tells when the unread parts of a structure have changed.</summary>
internal class UnreadPartsComparer() : ValueComparer<IList<UnreadStructurePartDto>>(
    (first, second) => UnreadPartsConverter.Write(first) == UnreadPartsConverter.Write(second),
    parts => UnreadPartsConverter.Write(parts).GetHashCode(StringComparison.Ordinal),
    parts => UnreadPartsConverter.Read(UnreadPartsConverter.Write(parts)));
