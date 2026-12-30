using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Views.Controls;

/// <summary>A SQL script that the user can change. Its syntax errors are underlined, and the mouse shows their messages.</summary>
public class ScriptEditor : TextViewer
{
    public static DependencyProperty ErrorsProperty { get; set; } = DependencyProperty.Register(nameof(Errors), typeof(IList<ISqlError>),
        typeof(ScriptEditor), new PropertyMetadata(null, (sender, _) => ((ScriptEditor)sender).ShowErrors()));

    private ErrorMarker _marker;
    private ToolTip _message = new() { Placement = PlacementMode.Mouse };

    public ScriptEditor() : base(false)
    {
        _marker = new ErrorMarker(Editor.TextArea.TextView);
        Editor.TextChanged += (_, _) => SetCurrentValue(TextProperty, Editor.Text);
        Editor.MouseHover += ShowMessage;
        Editor.MouseHoverStopped += (_, _) => _message.IsOpen = false;
        Unloaded += (_, _) => _message.IsOpen = false;
    }

    public IList<ISqlError>? Errors
    {
        get => (IList<ISqlError>?)GetValue(ErrorsProperty);
        set => SetValue(ErrorsProperty, value);
    }

    /// <summary>Puts the keyboard where an error starts.</summary>
    internal void GoTo(ISqlError error)
    {
        Editor.CaretOffset = _marker.GetArea(error).Offset;
        Editor.ScrollTo(error.Line, error.Column);
        Editor.TextArea.Focus();
    }

    private void ShowErrors()
    {
        _marker.Errors = Errors ?? [];
        _message.IsOpen = false;
        Editor.TextArea.TextView.InvalidateLayer(_marker.Layer);
    }

    private void ShowMessage(object sender, MouseEventArgs e)
    {
        if (Editor.GetPositionFromPoint(e.GetPosition(Editor)) is not { } position
            || _marker.Find(Editor.Document.GetOffset(position.Location)) is not { } error)
            return;

        _message.Content = error.Message;
        _message.IsOpen = true;
        e.Handled = true;
    }
}
