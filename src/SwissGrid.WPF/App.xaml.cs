using System.IO;
using System.Windows;
using System.Windows.Threading;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Pairing;
using SwissGrid.Core.Services;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Persistence;
using SwissGrid.WPF.Services;
using SwissGrid.WPF.ViewModels;
using SwissGrid.WPF.Views;

namespace SwissGrid.WPF;

/// <summary>
/// Application entry point and "composition root": the only place where the concrete
/// classes are chosen and connected together.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        // Storage: one JSON file per tournament in %LOCALAPPDATA%\SwissGrid\Tournaments.
        // On the first start of 2.2, the single tournament of 2.1 (and of version 1) is copied in.
        // "SwissGrid.exe --data <folder>" uses another library folder (e.g. for tests or a demo).
        string? customFolder = GetDataFolderArgument(e.Args);
        string libraryFolder = customFolder ?? JsonTournamentLibrary.DefaultFolder;
        var library = new JsonTournamentLibrary(libraryFolder, SendToRecycleBin);
        if (customFolder == null)
        {
            library.ImportOldFiles(JsonTournamentRepository.DefaultFilePath, JsonTournamentRepository.LegacyFilePath);
        }

        AppSettings settings = AppSettings.Load(Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(libraryFolder)) ?? libraryFolder,
            customFolder == null ? "settings.json" : Path.GetFileName(Path.GetFullPath(libraryFolder)) + ".settings.json"));

        // SwissGrid uses exactly one pairing system: Swiss. The service only knows the
        // abstract PairingStrategy type.
        PairingStrategy pairingStrategy = new SwissPairingStrategy();
        var tournamentService = new TournamentService(pairingStrategy);

        var session = new TournamentSession(
            library,
            filePath => new JsonTournamentRepository(filePath), // used by Export to a JSON file
            settings,
            tournamentService,
            new StandingsCalculator());
        session.OpenLast();

        var mainViewModel = new MainViewModel(session, new DialogService());
        var window = new MainWindow { DataContext = mainViewModel };
        MainWindow = window;
        window.Show();
    }

    /// <summary>Deleted tournaments go to the Windows Recycle Bin, so they can be restored.</summary>
    private static void SendToRecycleBin(string path) =>
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

    private static string? GetDataFolderArgument(string[] args)
    {
        int index = Array.FindIndex(args, a => a.Equals("--data", StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    /// <summary>
    /// Last line of defence: an unexpected error is shown instead of crashing silently.
    /// </summary>
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            "An unexpected error occurred:\n\n" + e.Exception.Message +
            "\n\nThe last successfully saved state of the tournament is still in its file.",
            "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
