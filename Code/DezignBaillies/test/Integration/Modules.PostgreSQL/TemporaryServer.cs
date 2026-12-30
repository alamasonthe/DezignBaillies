using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Npgsql;
using PostgreSQL;
using Xunit;

[assembly: AssemblyFixture(typeof(Integration.TemporaryServer))]

namespace Integration;

/// <summary>PostgreSQL server created in a temporary folder for one run of the tests, then deleted. No existing server is used.</summary>
public sealed class TemporaryServer : IAsyncLifetime
{
    private string? BinaryFolder { get; set; }
    private string Folder { get; set; } = "";
    private bool IsStarted { get; set; }
    private IList<string> Added { get; set; } = [];
    private string DataFolder => Path.Combine(Folder, "data");

    public int Port { get; set; }
    public string Password { get; set; } = $"Aa1!;'\"{Guid.NewGuid():N}";
    public string RootCertificatePath => Path.Combine(Folder, "root.crt");
    public string ClientCertificatePath => Path.Combine(Folder, "client.crt");
    public string ClientKeyPath => Path.Combine(Folder, "client.key");
    public string ClientKeyPassword { get; set; } = "key secret";
    public string PasswordFilePath => Path.Combine(Folder, "pgpass.conf");

    public async ValueTask InitializeAsync()
    {
        BinaryFolder = FindBinaryFolder();
        if (BinaryFolder is null)
            return;

        Folder = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
        Port = GetFreePort();
        var passwordFile = Path.Combine(Folder, "password.txt");
        await File.WriteAllTextAsync(passwordFile, Password);
        await RunAsync("initdb", true, "-D", DataFolder, "-U", "postgres", "-A", "scram-sha-256", $"--pwfile={passwordFile}", "-E", "UTF8", "--locale=C", "--no-sync");

        CreateCertificates();
        await File.WriteAllTextAsync(PasswordFilePath, $"localhost:{Port}:*:limited:{Password}\n");
        // The certificate is only valid for "localhost". Nothing is reachable from another computer.
        await File.AppendAllTextAsync(Path.Combine(DataFolder, "postgresql.conf"), $"""

            listen_addresses = 'localhost'
            port = {Port}
            fsync = off
            ssl = on
            ssl_ca_file = 'root.crt'
            """);
        await File.WriteAllTextAsync(Path.Combine(DataFolder, "pg_hba.conf"), """
            hostssl all certificate all cert
            host    all windows     all sspi map=anyone
            host    all trusted     all trust
            host    postgres refused all reject
            host    all all         all scram-sha-256
            """);
        await File.WriteAllTextAsync(Path.Combine(DataFolder, "pg_ident.conf"), "anyone /^(.*)$ windows\n");
        // The server keeps the output of this command open, so it cannot be read until the end.
        await RunAsync("pg_ctl", false, "start", "-D", DataFolder, "-l", Path.Combine(Folder, "server.log"), "-w", "-s");
        IsStarted = true;

        foreach (var database in new[] { "shop", "links", "details", "closed" })
            await ExecuteAsync("postgres", $"CREATE DATABASE {database}");
        await ExecuteAsync("postgres", $"""
            CREATE ROLE limited LOGIN PASSWORD '{Password.Replace("'", "''")}';
            CREATE ROLE refused LOGIN PASSWORD '{Password.Replace("'", "''")}';
            CREATE ROLE certificate LOGIN;
            CREATE ROLE windows LOGIN;
            CREATE ROLE trusted LOGIN;
            REVOKE CONNECT ON DATABASE closed FROM PUBLIC;
            """);
        foreach (var database in new[] { "shop", "links", "details" })
            await RunScriptAsync(database);
    }

    private Task RunScriptAsync(string database) => RunFileAsync(database, Path.Combine(AppContext.BaseDirectory, $"{database}.sql"));

    // Npgsql would cut the bodies written with BEGIN ATOMIC at each semicolon.
    private async Task RunFileAsync(string database, string path)
    {
        var (output, exitCode) = await StartAsync("psql", true, GetPsqlArguments(database, path, true));
        if (exitCode != 0)
            throw new InvalidOperationException(output);
    }

    private string[] GetPsqlArguments(string database, string path, bool isStopping) => ["-X", "-q", "-A", "-t", "-v", $"ON_ERROR_STOP={(isStopping ? 1 : 0)}",
        "-h", "localhost", "-p", Port.ToString(), "-U", "postgres", "-d", database, "-f", path];

    /// <returns>Name of the new database.</returns>
    public async Task<string> CreateDatabaseFromAsync(string file)
    {
        CreateSettings();
        var database = $"{file.ToLowerInvariant()}_{Guid.NewGuid():N}";
        await ExecuteAsync("postgres", $"CREATE DATABASE {database}");
        Added.Add(database);
        await RunFileAsync(database, Path.Combine(AppContext.BaseDirectory, $"{file}.sql"));
        return database;
    }

    /// <summary>The model must have no open connection.</summary>
    public async Task<string> CopyDatabaseAsync(string model)
    {
        var database = $"copy_{Guid.NewGuid():N}";
        await ExecuteAsync("postgres", $"CREATE DATABASE {database} TEMPLATE {model}");
        Added.Add(database);
        return database;
    }

    /// <summary>The other tests only expect the databases of the server.</summary>
    public async Task DeleteAddedDatabasesAsync()
    {
        foreach (var database in Added)
            await ExecuteAsync("postgres", $"DROP DATABASE {database} WITH (FORCE)");
        Added.Clear();
    }

    /// <summary>Runs a script as a user does, with psql.</summary>
    /// <param name="isStopping">Stops at the first error. By default, psql continues.</param>
    /// <returns>The results and the messages.</returns>
    public async Task<string> RunSqlAsync(string database, string sql, bool isStopping)
    {
        var path = Path.Combine(Folder, $"{Guid.NewGuid():N}.sql");
        await File.WriteAllTextAsync(path, sql);
        return (await StartAsync("psql", true, GetPsqlArguments(database, path, isStopping))).Output;
    }

    public async ValueTask DisposeAsync()
    {
        if (Folder.Length == 0)
            return;

        if (IsStarted)
            await RunAsync("pg_ctl", true, "stop", "-D", DataFolder, "-m", "immediate", "-w", "-s");
        Directory.Delete(Folder, true);
    }

    /// <summary>Settings of the owner of the server.</summary>
    public ConnectionSettings CreateSettings(string database = "shop")
    {
        Assert.SkipWhen(BinaryFolder is null, "PostgreSQL is required: install it, or set DEZIGNBAILLIES_POSTGRESQL_BIN to the folder of initdb.");
        return new ConnectionSettings
        {
            Server = "localhost", Port = Port, Database = database, UserName = "postgres", Password = Password, RootCertificatePath = RootCertificatePath
        };
    }

    public ConnectionSettings CreateLimitedSettings(string database = "shop")
    {
        var settings = CreateSettings(database);
        settings.UserName = "limited";
        return settings;
    }

    public async Task ExecuteAsync(string database, string sql)
    {
        var settings = CreateSettings(database);
        settings.Encryption = EncryptionEnum.Prefer;
        await using var connection = new NpgsqlConnection(ConnectionStringFactory.Create(settings, database));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    // The variable is useful for a version that is only extracted from its archive.
    private static string? FindBinaryFolder()
    {
        var installations = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
        var folders = Directory.Exists(installations)
            ? Directory.GetDirectories(installations).OrderByDescending(folder => int.TryParse(Path.GetFileName(folder), out var version) ? version : 0)
                .Select(folder => Path.Combine(folder, "bin"))
            : [];
        return folders.Prepend(Environment.GetEnvironmentVariable("DEZIGNBAILLIES_POSTGRESQL_BIN"))
            .FirstOrDefault(folder => folder is not null && File.Exists(Path.Combine(folder, "initdb.exe")));
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void CreateCertificates()
    {
        using var rootKey = RSA.Create(2048);
        var rootRequest = CreateRequest("Tests of Dezign'Baillies", rootKey);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var root = rootRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2));
        File.WriteAllText(RootCertificatePath, root.ExportCertificatePem());
        File.WriteAllText(Path.Combine(DataFolder, "root.crt"), root.ExportCertificatePem());

        using var serverKey = RSA.Create(2048);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        var serverRequest = CreateRequest("localhost", serverKey);
        serverRequest.CertificateExtensions.Add(names.Build());
        File.WriteAllText(Path.Combine(DataFolder, "server.crt"), Sign(serverRequest, root));
        File.WriteAllText(Path.Combine(DataFolder, "server.key"), serverKey.ExportPkcs8PrivateKeyPem());

        using var clientKey = RSA.Create(2048);
        File.WriteAllText(ClientCertificatePath, Sign(CreateRequest("certificate", clientKey), root));
        File.WriteAllText(ClientKeyPath, clientKey.ExportEncryptedPkcs8PrivateKeyPem(ClientKeyPassword,
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000)));
    }

    private static CertificateRequest CreateRequest(string name, RSA key) =>
        new($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    private static string Sign(CertificateRequest request, X509Certificate2 root)
    {
        using var certificate = request.Create(root, root.NotBefore, root.NotAfter, Guid.NewGuid().ToByteArray());
        return certificate.ExportCertificatePem();
    }

    private async Task RunAsync(string program, bool readsOutput, params string[] arguments)
    {
        var (output, exitCode) = await StartAsync(program, readsOutput, arguments);
        if (exitCode != 0)
            throw new InvalidOperationException($"{program} failed with the code {exitCode}. {output}");
    }

    private async Task<(string Output, int ExitCode)> StartAsync(string program, bool readsOutput, string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(BinaryFolder!, $"{program}.exe"), arguments)
        {
            RedirectStandardOutput = readsOutput,
            RedirectStandardError = readsOutput,
            CreateNoWindow = true
        };
        start.Environment["PGPASSWORD"] = Password;
        if (readsOutput)
            start.StandardOutputEncoding = start.StandardErrorEncoding = System.Text.Encoding.UTF8;
        using var process = Process.Start(start)!;
        var output = readsOutput
            ? string.Concat(await Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync()))
            : "";
        await process.WaitForExitAsync();
        return (output, process.ExitCode);
    }
}
