using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace DezignBaillies.Views.Controls;

/// <summary>The values of a database column. Each row has one line, and the tooltip shows the other lines of a value.</summary>
internal class ValueColumn : DataGridTextColumn
{
    public ValueColumn() => ElementStyle = null;

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var path = ((Binding)Binding).Path.Path;

        // The style of the cell shows that the value is missing.
        cell.SetBinding(FrameworkElement.TagProperty, new Binding(path) { Mode = BindingMode.OneTime, TargetNullValue = DBNull.Value });
        var text = (TextBlock)base.GenerateElement(cell, dataItem);
        text.SetBinding(FrameworkElement.ToolTipProperty, new Binding(path) { Mode = BindingMode.OneTime });
        text.MaxWidth = 400;
        text.MaxHeight = 18;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        return text;
    }
}
