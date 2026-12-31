using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace Bootstrap;

/// <summary>Tells .NET in which folders of the application the libraries are.</summary>
/// <remarks>
/// An application calls <see cref="Register"/> before anything else. This class must only use .NET itself: the other libraries cannot be found before.
/// Bootstrap.targets puts the libraries in these folders, and leaves this one beside the application.
/// </remarks>
public static class LibraryResolver
{
    private static IList<string> ManagedFolders { get; set; } =
    [
        Path.Combine(AppContext.BaseDirectory, "Managed", "DezignBaillies"),
        Path.Combine(AppContext.BaseDirectory, "Managed", "Nuget")
    ];

    private static string NativeFolder { get; set; } = Path.Combine(AppContext.BaseDirectory, "Native");

    public static void Register()
    {
        AssemblyLoadContext.Default.Resolving += FindManagedLibrary;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += FindNativeLibrary;
    }

    private static Assembly? FindManagedLibrary(AssemblyLoadContext context, AssemblyName name)
    {
        foreach (var folder in ManagedFolders)
        {
            var path = Path.Combine(folder, $"{name.Name}.dll");
            if (File.Exists(path))
                return context.LoadFromAssemblyPath(path);
        }

        return null;
    }

    private static IntPtr FindNativeLibrary(Assembly assembly, string name)
    {
        var path = Path.Combine(NativeFolder, $"{name}.dll");
        return File.Exists(path) ? NativeLibrary.Load(path) : IntPtr.Zero;
    }
}
