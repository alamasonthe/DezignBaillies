using DezignBaillies.Contracts.Databases;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

internal static class DatabaseQueryExtensions
{
    internal static IQueryable<DatabaseDto> IncludeStructure(this IQueryable<DatabaseDto> databases) => databases
        .AsSplitQuery()
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Columns)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.ForeignKeys)
            .ThenInclude(foreignKey => foreignKey.ColumnPairs)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Indexes).ThenInclude(index => index.Columns)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.UniqueConstraints)
            .ThenInclude(constraint => constraint.Columns)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.CheckConstraints)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Triggers)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Columns)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Indexes).ThenInclude(index => index.Columns)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Triggers)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Dependencies)
        .Include(item => item.Schemas).ThenInclude(schema => schema.StoredProcedures).ThenInclude(procedure => procedure.Parameters)
        .Include(item => item.Schemas).ThenInclude(schema => schema.StoredProcedures).ThenInclude(procedure => procedure.Dependencies)
        .Include(item => item.Schemas).ThenInclude(schema => schema.Functions).ThenInclude(function => function.Dependencies)
        .Include(item => item.Readings)
        .Include(item => item.SpecificKinds).ThenInclude(kind => kind.Objects);

    // DbSet already has a method named FindAsync. The location of the application database may have changed since the database was read.
    internal static async Task<DatabaseDto> FindSavedAsync(this IQueryable<DatabaseDto> databases, IDatabase database, CancellationToken cancellationToken) =>
        await databases.SingleOrDefaultAsync(item => item.Id == database.Id && item.Name == database.Name, cancellationToken)
            ?? throw new InvalidOperationException("The database is no longer in the application database.");
}
