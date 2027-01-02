using System.Reflection;
using System.Runtime.CompilerServices;

namespace Naming;

/// <summary>The names that the code of the domain chooses: types, properties, methods and values of the enumerations.</summary>
internal static class DomainNames
{
    private static BindingFlags Declared { get; set; } =
        BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    /// <returns>Each different name, with the place where it is found first.</returns>
    internal static IDictionary<string, string> Read(params IEnumerable<Assembly> assemblies) => assemblies
        .SelectMany(assembly => assembly.GetTypes())
        .Where(type => type.Namespace?.StartsWith("DezignBaillies.", StringComparison.Ordinal) == true && !IsGenerated(type))
        .SelectMany(type => GetMemberNames(type).Select(name => (Name: name, Place: $"{type.Name}.{name}")).Prepend((Name: GetName(type), Place: type.Name)))
        .GroupBy(item => item.Name)
        .ToDictionary(group => group.Key, group => group.First().Place);

    // The "I" of an interface and the "Enum" of an enumeration are conventions of the code, not words.
    private static string GetName(Type type)
    {
        var name = type.Name.Split('`')[0];
        if (type.IsInterface && name.StartsWith('I'))
            return name[1..];
        return type.IsEnum && name.EndsWith("Enum", StringComparison.Ordinal) ? name[..^"Enum".Length] : name;
    }

    private static IEnumerable<string> GetMemberNames(Type type)
    {
        if (type.IsEnum)
            return Enum.GetNames(type);

        var methods = type.GetMethods(Declared)
            .Where(method => !method.IsPrivate && !method.IsSpecialName && !IsGenerated(method) && method.GetBaseDefinition() == method)
            .Select(method => method.Name.EndsWith("Async", StringComparison.Ordinal) ? method.Name[..^"Async".Length] : method.Name);
        return type.GetProperties(Declared).Where(property => property.GetAccessors(true).Any(accessor => !accessor.IsPrivate)).Select(property => property.Name)
            .Concat(methods);
    }

    private static bool IsGenerated(MemberInfo member) => member.Name.Contains('<') || member.Name.Contains('.') || member.IsDefined(typeof(CompilerGeneratedAttribute), false);
}
