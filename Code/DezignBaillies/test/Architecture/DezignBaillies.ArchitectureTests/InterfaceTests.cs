using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class InterfaceTests
{
    [Fact]
    public void INT_001_InterfaceApplications_MayOnlyReferenceBootstrapContractsAndDesignSystem()
    {
        var model = new ArchitectureModel();
        var designSystem = model.Interface.Where(project => Path.GetFileName(project.FilePath) == "DesignSystem.csproj").ToList();
        Assert.Single(designSystem);

        var interfaces = model.Interface.Except(designSystem).ToList();
        model.Dependencies.MayOnlyReference(interfaces, model.Bootstrap, model.Contracts, designSystem);
        model.Dependencies.MayOnlyReference(designSystem);
    }

    [Fact]
    public void INT_002_Interface_MustNotUseEntityFrameworkOrSQLite()
    {
        var violations = new ArchitectureModel().Interface
            .SelectMany(project => project.Assembly.GetReferencedAssemblies())
            .Where(reference => reference.Name!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
                reference.Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(violations);
    }

    // The same types as DOM_004, DOM_005 and DOM_006.
    [Fact]
    public void INT_013_Interface_MustNotAccessFilesNetworkOrDatabases()
    {
        ExternalResourceRules.ForbidDependencies(new ArchitectureModel().Interface, "file system, network or database",
            ["System.IO.MemoryMappedFiles", "System.IO.Enumeration",
             "System.Net", "System.IO.Pipes",
             "System.Data", "Microsoft.Data", "Microsoft.EntityFrameworkCore", "Dapper", "Npgsql",
             "MySqlConnector", "MySql.Data", "Oracle.ManagedDataAccess", "MongoDB.Driver", "SQLite"],
            typeof(File), typeof(Directory), typeof(FileInfo), typeof(DirectoryInfo),
            typeof(FileSystemInfo), typeof(FileStream), typeof(FileSystemWatcher),
            typeof(DriveInfo), typeof(RandomAccess), typeof(System.IO.Compression.ZipFile));
    }
}
