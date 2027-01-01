using System.Windows;
using System.Windows.Input;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;
using SwissGrid.Core.Pairing;
using SwissGrid.Core.Statistics;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// Tournament Dashboard: a summary of the tournament, the current round and the
/// actions that are allowed in the current state (start, generate next round, complete).
/// </summary>
public class DashboardViewModel : PageViewModel
{
    public DashboardViewModel(TournamentSession session, IDialogService dialogs, Action<PageKind> navigate)
        : base(session, dialogs, navigate)
    {
        StartTournamentCommand = new RelayCommand(StartTournament, () => Tournament?.IsSetup == true);
        GenerateNextRoundCommand = new RelayCommand(GenerateNextRound, () => Tournament?.CanGenerateNextRound == true);
        CompleteTournamentCommand = new RelayCommand(CompleteTournament, () => Tournament?.CanComplete == true);
        EnterResultsCommand = new RelayCommand(() => Navigate(PageKind.Results), () => Tournament?.CurrentRound != null);
    }

    public override string Title => "Dashboard";

    public override string Icon => "\uE80A";

    public override PageKind Kind => PageKind.Dashboard;

    public override bool IsAvailable => Tournament != null;

    public ICommand StartTournamentCommand { get; }

    public ICommand GenerateNextRoundCommand { get; }

    public ICommand CompleteTournamentCommand { get; }

    public ICommand EnterResultsCommand { get; }

    public bool IsSetup => Tournament?.Status == TournamentStatus.Setup;

    public bool IsInProgress => Tournament?.Status == TournamentStatus.InProgress;

    public bool IsCompleted => Tournament?.Status == TournamentStatus.Completed;

    public string Name => Tournament?.Name ?? string.Empty;

    public string LocationText => string.IsNullOrEmpty(Tournament?.Location) ? "Not set" : Tournament.Location;

    public string StartDateText => Tournament?.StartDate.ToString("dd MMM yyyy") ?? string.Empty;

    public string StatusText => Tournament?.Status switch
    {
        TournamentStatus.Setup => "Setup",
        TournamentStatus.InProgress => "In progress",
        TournamentStatus.Completed => "Finished",
        _ => string.Empty
    };

    public string PlayersText => Stats == null ? string.Empty : $"{Stats.ActivePlayerCount}";

    public string PlayersNote
    {
        get
        {
            if (Stats == null)
            {
                return string.Empty;
            }

            var parts = new List<string>();
            if (Stats.WithdrawnCount > 0)
            {
                parts.Add($"{Stats.WithdrawnCount} withdrawn");
            }

            parts.Add(Stats.PlayersWithFideId == 0 ? "No FIDE IDs" : $"{Stats.PlayersWithFideId} with FIDE ID");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Statistics of the open tournament, recalculated on every refresh.</summary>
    public TournamentStatistics? Stats { get; private set; }

    public string AverageRatingText => Stats?.AverageRating?.ToString() ?? "–";

    public string RatingRangeText => Stats?.HighestRating == null
        ? "No rated player"
        : $"{Stats.LowestRating} – {Stats.HighestRating} · {Stats.RatedPlayerCount} rated";

    public string FideIdText => Stats == null ? string.Empty : $"{Stats.PlayersWithFideId} of {Stats.PlayerCount}";

    public string GamesPlayedText => Stats == null ? string.Empty : $"{Stats.GamesFinished}";

    public string GamesLeftText => Stats == null ? string.Empty : $"{Stats.GamesWaiting + Stats.GamesNotPairedYet}";

    public string GamesLeftDetails
    {
        get
        {
            if (Stats == null)
            {
                return string.Empty;
            }

            if (Stats.GamesWaiting + Stats.GamesNotPairedYet == 0)
            {
                return "All games played";
            }

            var parts = new List<string>();
            if (Stats.GamesWaiting > 0)
            {
                parts.Add($"{Stats.GamesWaiting} in play");
            }

            if (Stats.GamesNotPairedYet > 0)
            {
                parts.Add($"{Stats.GamesNotPairedYet} to pair");
            }

            return string.Join(" · ", parts);
        }
    }

    public string GamesPlayedNote => Stats == null || Stats.GamesFinished == 0
        ? "No result yet"
        : $"{RoundHelpers.Count(Stats.RoundsCompleted, "round")} complete";

    public string RoundsLeftText => Stats == null
        ? string.Empty
        : IsCompleted ? "Tournament finished"
        : Stats.RoundsRemaining == 0 ? "Last round in play"
        : $"{RoundHelpers.Count(Stats.RoundsRemaining, "round")} left";

    // Results card: a bar split into White wins, draws and Black wins.
    public bool HasGameResults => Stats != null && Stats.WhiteWins + Stats.Draws + Stats.BlackWins > 0;

    public GridLength WhiteWinsWidth => new(Stats?.WhiteWins ?? 0, GridUnitType.Star);

    public GridLength DrawsWidth => new(Stats?.Draws ?? 0, GridUnitType.Star);

    public GridLength BlackWinsWidth => new(Stats?.BlackWins ?? 0, GridUnitType.Star);

    public string WhiteWinsText => $"{Stats?.WhiteWinPercent ?? 0:0}%";

    public string DrawsText => $"{Stats?.DrawPercent ?? 0:0}%";

    public string BlackWinsText => $"{Stats?.BlackWinPercent ?? 0:0}%";

    // Special cases card: three small counters.
    public int ByeCount => Stats?.Byes ?? 0;

    public int ForfeitCount => Stats?.Forfeits ?? 0;

    public int LateEntryCount => Stats?.LateEntryCount ?? 0;

    public string ResultsSplitText => Stats == null || Stats.WhiteWins + Stats.Draws + Stats.BlackWins == 0
        ? "No game finished yet"
        : $"White {Stats.WhiteWinPercent:0}% · Draw {Stats.DrawPercent:0}% · Black {Stats.BlackWinPercent:0}%";

    public string SpecialResultsText => Stats == null
        ? string.Empty
        : $"{Stats.Byes} bye(s), {Stats.Forfeits} forfeit(s), {Stats.LateEntryCount} late entr{(Stats.LateEntryCount == 1 ? "y" : "ies")}";

    /// <summary>Progress of the whole tournament in percent (finished games / all expected games).</summary>
    public double ProgressPercent
    {
        get
        {
            if (Stats == null)
            {
                return 0;
            }

            int total = Stats.GamesFinished + Stats.GamesWaiting + Stats.GamesNotPairedYet;
            return IsCompleted ? 100 : total == 0 ? 0 : 100.0 * Stats.GamesFinished / total;
        }
    }

    public string RoundsText => Tournament == null
        ? string.Empty
        : $"{Tournament.Rounds.Count} of {Tournament.NumberOfRounds}";

    public string PairingSystemText => Session.Service.PairingStrategy.Name +
        " · Tie-breaks: Buchholz Cut-1, Buchholz, Sonneborn-Berger, Direct encounter, Wins";

    public string CurrentRoundText
    {
        get
        {
            if (IsCompleted)
            {
                return "Tournament finished";
            }

            Round? round = Tournament?.CurrentRound;
            if (round == null)
            {
                return "No round generated yet.";
            }

            int games = round.Matches.Count(m => !m.IsBye);
            int done = round.Matches.Count(m => !m.IsBye && m.HasResult);
            return $"Round {round.Number}: {done} of {games} results entered";
        }
    }

    /// <summary>Tells the user what to do next, or why an action is not available.</summary>
    public string NextStepText
    {
        get
        {
            if (Tournament == null)
            {
                return string.Empty;
            }

            switch (Tournament.Status)
            {
                case TournamentStatus.Setup:
                    IReadOnlyList<string> problems = Tournament.GetStartProblems();
                    return problems.Count == 0
                        ? "Ready to start."
                        : string.Join(" ", problems);

                case TournamentStatus.InProgress:
                    if (Tournament.CanComplete)
                    {
                        return Tournament.IsStoppedEarly
                            ? "Fewer than 2 players are left: the tournament can be finished now."
                            : "All rounds played: ready to finish.";
                    }

                    // An unfinished round is already shown by the card title and progress bar.
                    return Tournament.CurrentRound?.IsComplete == false
                        ? string.Empty
                        : Tournament.GetNextRoundProblem() ?? string.Empty;

                default:
                    return string.Empty;
            }
        }
    }

    public override void Refresh()
    {
        // Every displayed property is calculated from the tournament: refresh them all.
        Stats = Tournament == null ? null : TournamentStatistics.Calculate(Tournament);
        OnPropertyChanged(string.Empty);
    }

    private void StartTournament()
    {
        Tournament? tournament = Tournament;
        if (tournament == null)
        {
            return;
        }

        IReadOnlyList<string> problems = tournament.GetStartProblems();
        if (problems.Count > 0)
        {
            Dialogs.ShowError(string.Join("\n", problems), "Cannot start yet");
            return;
        }

        bool confirmed = Dialogs.Confirm(
            $"Start \"{tournament.Name}\" with {tournament.Players.Count} players and {tournament.NumberOfRounds} rounds?\n\n" +
            "After the start, players and tournament settings can no longer be changed.",
            "Start tournament");

        if (confirmed && ApplyChange(tournament.Start, "Tournament started."))
        {
            if (Dialogs.Confirm("The tournament has started. Generate the round 1 pairings now?", "Round 1"))
            {
                GenerateNextRound();
            }
        }
    }

    private void GenerateNextRound()
    {
        Tournament? tournament = Tournament;
        if (tournament == null)
        {
            return;
        }

        int roundNumber = tournament.NextRoundNumber;

        // Few players: sometimes the round has no pairing left without a rematch or a second bye.
        // The user can allow both now; otherwise the tournament could never be finished.
        bool enableRematches = false;
        if (!tournament.AllowRematches && tournament.CanGenerateNextRound)
        {
            PairingResult pairing = Session.Service.PairingStrategy.GeneratePairings(tournament);
            if (!pairing.IsSuccess)
            {
                // The engine knows the real reason: no new opponents, or no player left for the bye.
                enableRematches = Dialogs.Confirm(
                    $"{pairing.ErrorMessage}\n\n" +
                    "Allow rematches and second byes in this tournament? SwissGrid uses as few rematches as " +
                    "possible, and gives a second bye only when every player already had one.",
                    $"Round {roundNumber} cannot be paired");
                if (!enableRematches)
                {
                    return;
                }
            }
        }

        // Any other rule problem is a TournamentRuleException: ApplyChange shows its
        // explanation and nothing is changed.
        bool generated = ApplyChange(
            () =>
            {
                if (enableRematches)
                {
                    tournament.EnableRematches();
                }

                Session.Service.GenerateNextRound(tournament);
            },
            $"Round {roundNumber} pairings generated.",
            errorTitle: "Cannot generate the round");

        if (generated)
        {
            Navigate(PageKind.Pairings);
        }
    }

    private void CompleteTournament()
    {
        Tournament? tournament = Tournament;
        if (tournament == null)
        {
            return;
        }

        bool confirmed = Dialogs.Confirm(
            "Finish the tournament?\n\nResults can no longer be changed after this. Check the results of every round first.",
            "Finish tournament");

        if (confirmed && ApplyChange(tournament.Complete, "Tournament finished."))
        {
            Navigate(PageKind.FinalResults);
        }
    }
}
