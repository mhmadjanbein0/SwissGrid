using System.Windows;
using Microsoft.Win32;

namespace SwissGrid.WPF.Services;

/// <summary>
/// WPF implementation of <see cref="IDialogService"/> based on MessageBox and the
/// standard Open/Save file dialogs.
/// </summary>
public class DialogService : IDialogService
{
    private const string JsonFilter = "Tournament JSON file (*.json)|*.json|All files (*.*)|*.*";

    public bool Confirm(string message, string title)
    {
        return MessageBox.Show(Owner(), message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
               == MessageBoxResult.Yes;
    }

    public void ShowError(string message, string title = "Error")
    {
        MessageBox.Show(Owner(), message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public void ShowInfo(string message, string title)
    {
        MessageBox.Show(Owner(), message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public bool? AskYesNoCancel(string message, string title)
    {
        return MessageBox.Show(Owner(), message, title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question,
                MessageBoxResult.Cancel) switch
        {
            MessageBoxResult.Yes => true,
            MessageBoxResult.No => false,
            _ => null
        };
    }

    public string? AskSavePath(string title, ExportFormat format, string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = format.Filter,
            FileName = suggestedName + format.Extension,
            DefaultExt = format.Extension,
            AddExtension = true
        };

        return dialog.ShowDialog(Owner()) == true ? dialog.FileName : null;
    }

    public string? AskOpenJsonPath()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import tournament",
            Filter = JsonFilter,
            CheckFileExists = true
        };

        return dialog.ShowDialog(Owner()) == true ? dialog.FileName : null;
    }

    private static Window Owner() => Application.Current.MainWindow;
}
