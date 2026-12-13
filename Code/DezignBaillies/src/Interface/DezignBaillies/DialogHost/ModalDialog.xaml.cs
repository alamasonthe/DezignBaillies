using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Theming.Services;

namespace DezignBaillies.DialogHost;

public partial class ModalDialog : Window
{
    public ModalDialog(string title, FrameworkElement content, FrameworkElement? actions = null,
        string? iconName = null, string? titleBrushKey = null)
    {
        InitializeComponent();
        Title = title;
        if (titleBrushKey is not null && TryFindResource(titleBrushKey) is Brush)
            TitleText.SetResourceReference(ForegroundProperty, titleBrushKey);

        if (iconName is not null && IconService.FindFluentGlyph(iconName) is string glyph)
        {
            TitleIcon.Text = glyph;
            TitleIcon.Visibility = Visibility.Visible;
        }
        ContentHost.Content = content;
        ActionHost.Content = actions;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (Owner is ModalDialog parent)
        {
            ModalBackground.SetVisible(parent.DialogContent, parent.ModalOverlay, true);
            Closed += (_, _) => ModalBackground.SetVisible(parent.DialogContent, parent.ModalOverlay, false);
        }
        else if (Owner is MainWindow owner)
        {
            owner.SetModalBackground(true);
            Closed += (_, _) => owner.SetModalBackground(false);
        }

        // A click can land on any visible window behind a nested dialog.
        for (Window? ancestor = Owner; ancestor != null; ancestor = ancestor.Owner)
        {
            if (PresentationSource.FromVisual(ancestor) is not HwndSource source)
                continue;

            source.AddHook(HandleOwnerMessage);
            Closed += (_, _) => source.RemoveHook(HandleOwnerMessage);
        }
    }

    private nint HandleOwnerMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        // ShowDialog disables owner input. WM_SETCURSOR still identifies the triggering mouse message.
        int wmSetCursor = 0x0020;
        int wmLeftButtonDown = 0x0201;
        if (message != wmSetCursor || wParam != hwnd || ((lParam >> 16) & 0xFFFF) != wmLeftButtonDown)
            return 0;

        if (!CanDismissFromOutside())
            return 0;

        handled = true;
        Dispatcher.InvokeAsync(() =>
        {
            if (CanDismissFromOutside())
                Close();
        });
        return 1;
    }

    public bool DismissOnOutsideClick { get; set; } = true;

    // WPF disables the native window while a child dialog or file picker is active.
    private bool CanDismissFromOutside()
    {
        return DismissOnOutsideClick && IsVisible && IsWindowEnabled(new WindowInteropHelper(this).Handle);
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(nint hwnd);

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
