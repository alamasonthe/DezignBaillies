using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Structure;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Protection;

/// <summary>
/// Encrypts and decrypts, inside the DTOs of a database, every text that can contain SQL. The names stay readable, because they are searched and unique.
/// </summary>
internal class StructureTextProtection
{
    private static string UnreadableReason { get; set; } =
        "The SQL texts were saved by another Windows account or on another computer. Select Structure to read them again.";

    private Func<string, string?> _change;
    private ISet<StructureKindEnum> _unreadParts = new HashSet<StructureKindEnum>();
    private bool _hasUnreadTexts;

    private StructureTextProtection(Func<string, string?> change)
    {
        _change = change;
    }

    /// <summary>Encrypts the texts with a new key.</summary>
    internal static void Protect(DatabaseDto database, ITextProtection protection)
    {
        using var cipher = SqlTextCipher.Create(protection, out var protectedKey);
        new StructureTextProtection(cipher.Encrypt).ChangeTexts(database);
        database.ProtectedTextKey = protectedKey;
    }

    /// <summary>Decrypts the texts. The ones that cannot be read become null, and the unread parts tell it.</summary>
    /// <returns>Why some texts cannot be read, or null.</returns>
    internal static string? Unprotect(DatabaseDto database, ITextProtection protection)
    {
        using var cipher = SqlTextCipher.Open(protection, database.ProtectedTextKey);
        var texts = new StructureTextProtection(cipher.Decrypt);
        texts.ChangeTexts(database);
        if (database.UnreadParts is { } parts)
            texts.AddUnreadParts(parts);

        return texts._hasUnreadTexts ? UnreadableReason : null;
    }

    private void AddUnreadParts(IList<UnreadStructurePartDto> parts)
    {
        foreach (var kind in _unreadParts.Order())
        {
            var part = parts.FirstOrDefault(item => item.Part == kind);
            if (part is null)
                parts.Add(part = new UnreadStructurePartDto { Part = kind });
            (part.State, part.Reason) = (ReadingStateEnum.Partial, AddReason(part.Reason));
        }
    }

    private static string AddReason(string? reason) => reason is null ? UnreadableReason : $"{reason} {UnreadableReason}";

    #region Texts

    private void ChangeTexts(DatabaseDto database)
    {
        foreach (var table in database.Tables)
            ChangeTable(table);
        foreach (var view in database.Views)
        {
            view.Definition = Change(view.Definition, StructureKindEnum.Views);
            view.DependenciesError = Change(view.DependenciesError);
            ChangeIndexes(view.Indexes);
            ChangeTriggers(view.Triggers);
        }
        foreach (var procedure in database.StoredProcedures)
        {
            procedure.Definition = Change(procedure.Definition, StructureKindEnum.Procedures);
            procedure.DependenciesError = Change(procedure.DependenciesError);
        }
        foreach (var function in database.Functions)
        {
            function.Definition = Change(function.Definition, StructureKindEnum.Functions);
            function.DependenciesError = Change(function.DependenciesError);
        }

        foreach (var reading in database.SpecificDatabaseObjectReadings)
            ChangeSpecificDatabaseObjects(reading);
    }

    private void ChangeTable(TableDto table)
    {
        ChangeProperties(table.SpecificDatabaseObjectProperties);
        ChangeProperties(table.PrimaryKeyProperties);
        foreach (var column in table.Columns)
        {
            column.DefaultExpression = Change(column.DefaultExpression, StructureKindEnum.ColumnDefaults);
            column.ComputedExpression = Change(column.ComputedExpression, StructureKindEnum.GeneratedColumns);
            ChangeProperties(column.SpecificDatabaseObjectProperties);
        }
        foreach (var constraint in table.CheckConstraints)
        {
            constraint.Expression = Change(constraint.Expression, StructureKindEnum.CheckConstraints);
            ChangeProperties(constraint.SpecificDatabaseObjectProperties);
        }
        foreach (var foreignKey in table.ForeignKeys)
            ChangeProperties(foreignKey.SpecificDatabaseObjectProperties);
        foreach (var constraint in table.UniqueConstraints)
            ChangeProperties(constraint.SpecificDatabaseObjectProperties);
        ChangeIndexes(table.Indexes);
        ChangeTriggers(table.Triggers);
    }

    private void ChangeIndexes(IList<IndexDto> indexes)
    {
        foreach (var index in indexes)
        {
            index.FilterExpression = Change(index.FilterExpression, StructureKindEnum.Indexes);
            index.Definition = Change(index.Definition, StructureKindEnum.Indexes);
            foreach (var column in index.Columns)
                column.Expression = Change(column.Expression, StructureKindEnum.Indexes);
            ChangeProperties(index.SpecificDatabaseObjectProperties);
        }
    }

    private void ChangeTriggers(IList<TriggerDto> triggers)
    {
        foreach (var trigger in triggers)
        {
            trigger.Definition = Change(trigger.Definition, StructureKindEnum.Triggers);
            ChangeProperties(trigger.SpecificDatabaseObjectProperties);
        }
    }

    private void ChangeSpecificDatabaseObjects(SpecificDatabaseObjectReadingDto reading)
    {
        var isUnread = false;
        foreach (var item in reading.SpecificDatabaseObjects)
        {
            var hadDefinition = item.Definition is not null;
            item.Definition = Change(item.Definition);
            item.IsDefinitionReadable &= !hadDefinition || item.Definition is not null;
            isUnread |= ChangeValues(item.Properties) || (hadDefinition && item.Definition is null);
        }

        // Each type has its own reading.
        if (isUnread)
            (reading.State, reading.Reason) = (ReadingStateEnum.Partial, AddReason(reading.Reason));
    }

    private void ChangeProperties(IList<SpecificDatabaseObjectPropertyDto> properties)
    {
        if (ChangeValues(properties))
            _unreadParts.Add(StructureKindEnum.SpecificDatabaseObjectProperties);
    }

    // All the values, because a module does not have to tell which ones are SQL.
    private bool ChangeValues(IList<SpecificDatabaseObjectPropertyDto> properties)
    {
        var isUnread = false;
        foreach (var property in properties.Where(property => property.Value is not null))
        {
            property.Value = Change(property.Value);
            property.IsReadable &= property.Value is not null;
            isUnread |= property.Value is null;
        }
        return isUnread;
    }

    private string? Change(string? text, StructureKindEnum? part = null)
    {
        if (text is null)
            return null;

        var result = _change(text);
        if (result is null)
        {
            _hasUnreadTexts = true;
            if (part is { } unread)
                _unreadParts.Add(unread);
        }
        return result;
    }

    #endregion
}
