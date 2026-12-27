using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.EF;

namespace PersistenceSqlite;

public class ApplicationStorage : IApplicationStorage
{
    private ISettingsService _settings;
    private ILogger _logger;
    private SemaphoreSlim _preparation = new(1);

    // Null until the database is ready.
    private string? _path;

    public TimeSpan UpdateTimeout { get; set; } = TimeSpan.FromSeconds(15);

    public ApplicationStorage(ISettingsService settings, ILogger logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public async Task<string?> PrepareAsync()
    {
        await _preparation.WaitAsync();
        try
        {
            var path = (await _settings.GetSetting("DatabasePath"))?.Trim();
            var error = string.IsNullOrEmpty(path)
                ? "The database location is missing in the settings."
                : await UpdateDatabaseAsync(path);

            _path = error is null ? path : null;
            if (error is not null)
                _logger.Log(LogLevelEnum.Error, error);

            return error;
        }
        catch (Exception error)
        {
            // The application must stay open, whatever the problem, so that the location can be changed.
            _path = null;
            _logger.Log(LogLevelEnum.Error, $"Application database not ready: {error}");
            return $"The application database could not be opened: {error.Message}";
        }
        finally
        {
            _preparation.Release();
        }
    }

    internal ApplicationDbContext OpenContext()
    {
        return CreateContext(_path ?? throw new InvalidOperationException("The application database is not ready."));
    }

    protected virtual ApplicationDbContext CreateContext(string path)
    {
        return new ApplicationDbContext(new DbContextOptionsBuilder().UseSqlite(ApplicationDbContext.GetConnectionString(path)).Options);
    }

    private async Task<string?> UpdateDatabaseAsync(string path)
    {
        await using var context = CreateContext(path);
        return await new DatabaseUpdater(context, path, UpdateTimeout).UpdateAsync();
    }
}
