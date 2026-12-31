using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the SQL text of a table, a view, a stored procedure or a function.</summary>
public partial class SqlPanel : UserControl
{
    public static DependencyProperty SyntaxProperty { get; set; } =
        DependencyProperty.Register(nameof(Syntax), typeof(ISqlSyntax), typeof(SqlPanel));

    public SqlPanel() => InitializeComponent();

    /// <summary>The SQL dialect of the database, or null to show the text without colors.</summary>
    public ISqlSyntax? Syntax
    {
        get => (ISqlSyntax?)GetValue(SyntaxProperty);
        set => SetValue(SyntaxProperty, value);
    }
}
