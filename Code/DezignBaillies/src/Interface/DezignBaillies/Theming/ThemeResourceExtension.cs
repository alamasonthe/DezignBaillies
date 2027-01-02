using System.ComponentModel;
using System.Windows;
using System.Windows.Markup;

namespace DezignBaillies.Theming;

[MarkupExtensionReturnType(typeof(object))]
public sealed class ThemeResourceExtension : MarkupExtension
{
    private static Lazy<ResourceDictionary> _designResources = new(() => new ThemeResources());

    public ThemeResourceExtension(object resourceKey)
    {
        ResourceKey = resourceKey;
    }

    [ConstructorArgument("resourceKey")]
    public object ResourceKey { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (IsInDesignMode(serviceProvider))
        {
            return _designResources.Value[ResourceKey]
                ?? throw new InvalidOperationException(
                    $"Missing theme resource {ResourceKey}");
        }

        return new DynamicResourceExtension(ResourceKey)
            .ProvideValue(serviceProvider);
    }

    private static bool IsInDesignMode(IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService(typeof(IProvideValueTarget))
                is IProvideValueTarget
            {
                TargetObject: DependencyObject target
            })
        {
            return DesignerProperties.GetIsInDesignMode(target);
        }

        return (bool)DesignerProperties.IsInDesignModeProperty
            .GetMetadata(typeof(DependencyObject))
            .DefaultValue;
    }
}
