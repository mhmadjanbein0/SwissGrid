using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SwissGrid.WPF.ViewModels;

namespace SwissGrid.WPF.Views;

/// <summary>
/// Layout only (see HomeView.xaml). All logic is in the view model bound as DataContext;
/// this file only opens the row menu and handles the double-click on a row.
/// </summary>
public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    /// <summary>Double-click on a row opens that tournament.</summary>
    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HomeViewModel vm &&
            (e.OriginalSource as DependencyObject) is { } source &&
            FindParent<DataGridRow>(source)?.Item is TournamentRowViewModel row &&
            vm.OpenCommand.CanExecute(row))
        {
            vm.OpenCommand.Execute(row);
        }
    }

    /// <summary>The "⋯" button opens its menu with a left click.</summary>
    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { ContextMenu: { } menu } button)
        {
            button.Tag = DataContext; // the menu items reach the page commands through Tag
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.DataContext = button.DataContext;
            menu.IsOpen = true;
        }
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        DependencyObject? current = child;
        while (current != null && current is not T)
        {
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return current as T;
    }
}
