using System.Windows;

namespace TestTheme;

public class Example(string file, string name, object value)
{
    public string File { get; set; } = file;
    public string Name { get; set; } = name;
    public object Value { get; set; } = value;
    public Type Target { get; set; } = value is Style style ? style.TargetType : value.GetType();
    public string Kind => Value is string ? "Color" : Target.Name;

    public FrameworkElement Create() => Value is Style style
        ? Samples.Create(Name, style)
        : Samples.Measure(Name, Value);
}
