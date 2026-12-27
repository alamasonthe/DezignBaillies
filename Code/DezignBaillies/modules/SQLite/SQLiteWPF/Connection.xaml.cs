using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SQLiteWPF;

public partial class Connection : UserControl
{
    public Connection(object settings)
    {
        InitializeComponent();
        DataContext = settings;
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Select a SQLite database",
            Filter = "SQLite databases (*.db, *.sqlite, *.sqlite3, *.db3)|*.db;*.sqlite;*.sqlite3;*.db3|All files (*.*)|*.*"
        };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            FilePath.SetCurrentValue(TextBox.TextProperty, picker.FileName);
    }

    private void Connect(object sender, RoutedEventArgs e)
    {
        var dialog = Window.GetWindow(this);
        if (!File.Exists(FilePath.Text))
        {
            MessageBox.Show(dialog, "Select an existing database file.", dialog.Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            FilePath.Focus();
            return;
        }
        dialog.DialogResult = true;
    }
}
