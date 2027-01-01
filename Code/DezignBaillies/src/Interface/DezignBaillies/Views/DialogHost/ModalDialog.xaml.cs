using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DezignBaillies.Views.DialogHost;

public partial class ModalDialog : Window
{
    public ModalDialog(string title, FrameworkElement page,
        string? iconName = null, string? iconStyleKey = null, string? titleStyleKey = null)
    {
        InitializeComponent();
        Title = title;
        if (iconStyleKey is not null)
            TitleIcon.SetResourceReference(StyleProperty, iconStyleKey);
        if (titleStyleKey is not null)
            TitleText.SetResourceReference(StyleProperty, titleStyleKey);

        if (!string.IsNullOrEmpty(iconName))
        {
            TitleIcon.IconName = iconName;
            TitleIcon.Visibility = Visibility.Visible;
        }
        ContentHost.Content = page;
        ActionHost.Content = page.Resources["DialogActions"];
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

    /// <summary>What the application adds between the page and its actions, or null.</summary>
    public object? Footer
    {
        get => FooterHost.Content;
        set => FooterHost.Content = value;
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
