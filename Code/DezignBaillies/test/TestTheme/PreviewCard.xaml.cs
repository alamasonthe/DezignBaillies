using System.Windows.Controls;

namespace TestTheme;

public partial class PreviewCard : UserControl
{
    public PreviewCard(IList<Example> choices)
    {
        InitializeComponent();
        Kind.Text = choices[0].Kind;
        Count.Text = choices.Count == 1 ? "1 option" : $"{choices.Count} options";
        Styles.ItemsSource = choices;
        Styles.SelectedItem = choices.FirstOrDefault(item => item.Name == "Button.Command") ?? choices[0];
    }

    private void ChangeStyle(object sender, SelectionChangedEventArgs e)
    {
        if (Styles.SelectedItem is Example example)
            Preview.Content = example.Create();
    }
}
