using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SwissGrid.WPF.Views;

/// <summary>
/// Layout only (see PlayersView.xaml). All logic is in the view model bound as DataContext;
/// this file only selects the row under the mouse on a right-click, before its menu opens.
/// </summary>
public partial class PlayersView : UserControl
{
    public PlayersView()
    {
        InitializeComponent();
    }

    private void OnRowRightClick(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? current = e.OriginalSource as DependencyObject;
        while (current != null && current is not DataGridRow)
        {
            current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }

        if (current is DataGridRow row)
        {
            row.IsSelected = true;
        }
    }
}
