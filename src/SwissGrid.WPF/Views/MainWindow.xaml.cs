using System.ComponentModel;
using System.Windows;
using SwissGrid.WPF.Services;
using SwissGrid.WPF.ViewModels;

namespace SwissGrid.WPF.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Window and taskbar icon: the SwissGrid logo when it is in the Assets folder.
        if (AppBranding.WindowIcon != null)
        {
            Icon = AppBranding.WindowIcon;
        }

        FitToScreen();
    }

    /// <summary>
    /// Gives the window a "restored" size that fits the screen it opens on, centred,
    /// then opens it maximized. Without this, the restore button (next to X) went back
    /// to a fixed 1280 x 800 window, which is taller than many laptop screens.
    /// </summary>
    private void FitToScreen()
    {
        Rect workArea = SystemParameters.WorkArea;

        MinWidth = Math.Min(MinWidth, workArea.Width);
        MinHeight = Math.Min(MinHeight, workArea.Height);
        Width = Math.Max(MinWidth, Math.Min(1280, workArea.Width * 0.85));
        Height = Math.Max(MinHeight, Math.Min(800, workArea.Height * 0.9));
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Top + (workArea.Height - Height) / 2;

        WindowState = WindowState.Maximized;
    }

    /// <summary>Opens the export menu under the Export button (a left click, not only a right click).</summary>
    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (ExportButton.ContextMenu is { } menu)
        {
            menu.DataContext = DataContext;
            menu.PlacementTarget = ExportButton;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    /// <summary>
    /// View-specific behaviour only: ask the view model whether the window may close.
    /// </summary>
    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && !viewModel.ConfirmClose())
        {
            e.Cancel = true;
        }
    }
}
