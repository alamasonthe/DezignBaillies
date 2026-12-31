using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using DezignBaillies.Application;
using DezignBaillies.ArchitectureTests.Common;
using DezignBaillies.Contracts.Catalog;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class DomainTests
{
    [Fact]
    public void DOM_001_Contracts_MustNotReferenceAnyProject()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.Contracts);
    }

    [Fact]
    public void DOM_002_OtherDomainProjects_MayOnlyReferenceDomain()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.OtherDomainProjects, model.Domain);
    }

    [Fact]
    public void DOM_003_Contracts_MustNotDeclareClasses()
    {
        var types = typeof(IFeatureCatalog).Assembly.GetTypes();
        Assert.DoesNotContain(types, type => type.IsClass &&
            !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false));
    }

    [Fact]
    public void DOM_004_Domain_MustNotAccessFileSystem()
    {
        ExternalResourceRules.ForbidDependencies("file system",
            ["System.IO.MemoryMappedFiles", "System.IO.Enumeration"],
            typeof(File), typeof(Directory), typeof(FileInfo), typeof(DirectoryInfo),
            typeof(FileSystemInfo), typeof(FileStream), typeof(FileSystemWatcher),
            typeof(DriveInfo), typeof(RandomAccess), typeof(System.IO.Compression.ZipFile));
    }

    [Fact]
    public void DOM_005_Domain_MustNotAccessNetwork()
    {
        ExternalResourceRules.ForbidDependencies("network",
            ["System.Net", "System.IO.Pipes"]);
    }

    [Fact]
    public void DOM_006_Domain_MustNotAccessDatabases()
    {
        ExternalResourceRules.ForbidDependencies("database",
            ["System.Data", "Microsoft.Data", "Microsoft.EntityFrameworkCore", "Dapper", "Npgsql",
             "MySqlConnector", "MySql.Data", "Oracle.ManagedDataAccess", "MongoDB.Driver", "SQLite"]);
    }

    [Fact]
    public void DOM_007_Domain_MustNotAccessOperatingSystem()
    {
        ExternalResourceRules.ForbidDependencies("operating system",
            ["Microsoft.Win32", "System.Management"],
            typeof(Environment), typeof(OperatingSystem), typeof(Console),
            typeof(System.Runtime.InteropServices.RuntimeInformation), typeof(System.Runtime.InteropServices.Marshal),
            typeof(System.Security.Principal.WindowsIdentity));
    }

    [Fact]
    public void DOM_008_Domain_MustNotStartProcesses()
    {
        ExternalResourceRules.ForbidDependencies("process",
            [],
            typeof(System.Diagnostics.Process), typeof(System.Diagnostics.ProcessStartInfo));
    }

    [Fact]
    public void DOM_009_Domain_MustNotLoadAssemblies()
    {
        ExternalResourceRules.ForbidDependencies("assembly loading",
            ["System.Runtime.Loader", "System.Reflection.Emit"],
            typeof(System.Reflection.Assembly), typeof(System.Reflection.AssemblyName),
            typeof(AppDomain), typeof(System.Runtime.InteropServices.NativeLibrary));
    }

    [Fact]
    public void DOM_010_Domain_MayOnlyUseApprovedNuGetPackages()
    {
        ExternalResourceRules.CheckPackages();
    }

    [Fact]
    public void DOM_011_DomainFolders_MustOnlyDependOnTheFoldersBeforeThem()
    {
        IList<string> folders = [".Databases.", ".Structure.", ".Diagrams.", ".Display.", ".Documentation."];
        var types = new ArchLoader().LoadAssemblies(typeof(IFeatureCatalog).Assembly, typeof(EntityFactory).Assembly).Build().Types;
        string? FindFolder(string name) => folders.FirstOrDefault(folder => name.Contains(folder, StringComparison.Ordinal));
        var links = types.Where(type => FindFolder(type.FullName) is not null).SelectMany(type => type.GetTypeDependencies(), (type, target) => (Type: type, Target: target))
            .Where(link => FindFolder(link.Target.FullName) is not null).ToList();
        Assert.Equal(folders.Order(), links.Select(link => FindFolder(link.Type.FullName)!).Distinct().Order());
        Assert.Empty(links.Where(link => folders.IndexOf(FindFolder(link.Target.FullName)!) > folders.IndexOf(FindFolder(link.Type.FullName)!))
            .Select(link => $"{link.Type.FullName} -> {link.Target.FullName}").Distinct());
    }
}
