using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using SqlServer;
using Xunit;

[assembly: AssemblyFixture(typeof(Integration.TemporaryServer))]

namespace Integration;

/// <summary>LocalDB instance created for one run of the tests, then deleted. No existing server is used.</summary>
public sealed class TemporaryServer : IAsyncLifetime
{
    private string InstanceName { get; set; } = $"DezignBailliesTests_{Guid.NewGuid():N}";
    private string Folder { get; set; } = "";
    private string? MissingReason { get; set; }

    public string Server => $@"(localdb)\{InstanceName}";
    public string UserName { get; set; } = "limited";
    public string Password { get; set; } = $"Aa1!;'\"{Guid.NewGuid():N}";

    public async ValueTask InitializeAsync()
    {
        try
        {
            await RunLocalDbAsync("create", InstanceName, "-s");
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            MissingReason = $"SQL Server LocalDB is required: {error.Message}";
            return;
        }

        Folder = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
        foreach (var database in new[] { "Shop", "Links", "Details" })
            await CreateDatabaseAsync(database);
        await ExecuteAsync("master", $"CREATE LOGIN {UserName} WITH PASSWORD = '{Password.Replace("'", "''")}'");
        await ExecuteAsync("Shop", $"CREATE USER {UserName}");
        await ExecuteAsync("Details", $"CREATE USER {UserName}");

        await ExecuteScriptAsync("Shop");
        await ExecuteScriptAsync("Links");
        await ExecuteScriptAsync("Details");
    }

    private Task CreateDatabaseAsync(string database) =>
        ExecuteAsync("master", $"CREATE DATABASE {database} ON (NAME = {database}, FILENAME = '{Path.Combine(Folder, $"{database}.mdf")}')");

    /// <summary>Creates a database that one test can change.</summary>
    /// <returns>The name of the database.</returns>
    public async Task<string> CreateDatabaseFromAsync(string script)
    {
        Assert.SkipWhen(MissingReason is not null, MissingReason ?? "");
        var database = $"{script}_{Guid.NewGuid():N}";
        await CreateDatabaseAsync(database);
        await ExecuteScriptAsync(database, script);
        return database;
    }

    private Task ExecuteScriptAsync(string database) => ExecuteScriptAsync(database, database);

    // The schemas and the views need their own batch.
    private async Task ExecuteScriptAsync(string database, string file)
    {
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, $"{file}.sql"));
        foreach (var batch in script.ReplaceLineEndings("\n").Split("\nGO\n"))
            await ExecuteAsync(database, batch);
    }

    public async ValueTask DisposeAsync()
    {
        if (MissingReason is not null)
            return;

        await RunLocalDbAsync("stop", InstanceName, "-k");
        await RunLocalDbAsync("delete", InstanceName);

        // LocalDB forgets the instance but leaves its folder.
        var instanceFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Microsoft SQL Server Local DB", "Instances", InstanceName);
        if (Directory.Exists(instanceFolder))
            Directory.Delete(instanceFolder, true);
        if (Folder.Length > 0)
            Directory.Delete(Folder, true);
    }

    public ConnectionSettings CreateSettings(string database = "Shop")
    {
        Assert.SkipWhen(MissingReason is not null, MissingReason ?? "");
        return new ConnectionSettings { Server = Server, Database = database, TrustServerCertificate = true };
    }

    public ConnectionSettings CreateLimitedSettings(string database = "Shop")
    {
        var settings = CreateSettings(database);
        settings.Authentication = AuthenticationEnum.SqlLogin;
        settings.UserName = UserName;
        settings.Password = Password;
        return settings;
    }

    public async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new SqlConnection(ConnectionStringFactory.Create(
            new ConnectionSettings { Server = Server, TrustServerCertificate = true }, database));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task RunLocalDbAsync(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("sqllocaldb", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        })!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(output.Trim());
    }
}
