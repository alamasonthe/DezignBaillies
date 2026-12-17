using System.IO;
using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Contributions.Type;
using Microsoft.Win32;
using SQLite;

namespace SQLiteWPF;

public partial class Connection : UserControl, IConnectionPage
{
    public Connection()
    {
        InitializeComponent();
    }

    public IContributionInfo Info { get; set; } = null!;
    public InterfaceTypeEnum InterfaceType { get; set; } = InterfaceTypeEnum.Wpf;
    public string? ConnectionSettingsJson { get; set; }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Select a SQLite database",
            Filter = "SQLite databases (*.db, *.sqlite, *.sqlite3, *.db3)|*.db;*.sqlite;*.sqlite3;*.db3|All files (*.*)|*.*"
        };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            FilePath.Text = picker.FileName;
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
        ConnectionSettingsJson = new ConnectionSettings { DatabaseFilePath = FilePath.Text }.ToJson();
        dialog.DialogResult = true;
    }
}
