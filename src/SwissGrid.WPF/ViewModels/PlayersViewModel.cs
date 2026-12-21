using System.Collections.ObjectModel;
using System.Windows.Input;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// Player Registration screen: a DataGrid of registered players and a form to
/// add, edit or remove a player. After the start: late entries, corrections of the
/// player's information, and withdrawal. Everything is locked once the tournament is finished.
/// </summary>
public class PlayersViewModel : PageViewModel
{
    private Player? _selectedPlayer;
    private string _fullName = string.Empty;
    private string _ratingText = "0";
    private string _nationality = string.Empty;
    private DateTime? _dateOfBirth;
    private string _fideIdText = string.Empty;

    public PlayersViewModel(TournamentSession session, IDialogService dialogs, Action<PageKind> navigate)
        : base(session, dialogs, navigate)
    {
        AddCommand = new RelayCommand(AddPlayer, () => Tournament?.CanAddPlayers == true);
        UpdateCommand = new RelayCommand(UpdatePlayer, () => IsEditable && SelectedPlayer != null);
        RemoveCommand = new RelayCommand(RemovePlayer, () => CanRemoveSelected);
        WithdrawCommand = new RelayCommand(WithdrawPlayer,
            () => Tournament?.Status == TournamentStatus.InProgress && SelectedPlayer is { IsWithdrawn: false });
        ReinstateCommand = new RelayCommand(ReinstatePlayer,
            () => Tournament?.Status == TournamentStatus.InProgress && SelectedPlayer?.WithdrawnAfterRound == Tournament.Rounds.Count);
        ClearFormCommand = new RelayCommand(ClearForm, () => IsEditable);
    }

    public override string Title => "Players";

    public override string Icon => "\uE716";

    public override PageKind Kind => PageKind.Players;

    public override bool IsAvailable => Tournament != null;

    public ObservableCollection<PlayerRow> Players { get; } = new();

    public ICommand AddCommand { get; }

    public ICommand UpdateCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand ClearFormCommand { get; }

    public ICommand WithdrawCommand { get; }

    public ICommand ReinstateCommand { get; }

    /// <summary>The form can be used until the tournament is finished.</summary>
    public bool IsEditable => Tournament != null && Tournament.Status != TournamentStatus.Completed;

    public bool IsLocked => Tournament?.Status == TournamentStatus.Completed;

    public bool IsStarted => Tournament?.Status == TournamentStatus.InProgress;

    public string StartedText => Tournament?.CanAddLateEntry == true
        ? $"New players join round {Tournament.NextRoundNumber} as late entries."
        : "All rounds are paired: no more late entries.";

    private bool CanRemoveSelected => Tournament != null && SelectedPlayer != null &&
        (Tournament.IsSetup || (IsStarted && SelectedPlayer.JoinedRound > Tournament.Rounds.Count));

    public IReadOnlyList<MetaItem> PlayerCountText
    {
        get
        {
            if (Tournament == null)
            {
                return Array.Empty<MetaItem>();
            }

            int count = Tournament.Players.Count(p => !p.IsWithdrawn);
            int withdrawn = Tournament.Players.Count(p => p.IsWithdrawn);
            var items = new List<MetaItem> { new(MetaItem.People, RoundHelpers.Count(count, "player")) };
            if (withdrawn > 0)
            {
                items.Add(new MetaItem(MetaItem.Warning, $"{withdrawn} withdrawn"));
            }

            if (Tournament.IsSetup)
            {
                items.Add(count >= Tournament.MinimumPlayers
                    ? new MetaItem(MetaItem.Done, $"Minimum of {Tournament.MinimumPlayers} reached")
                    : new MetaItem(MetaItem.Waiting, $"At least {Tournament.MinimumPlayers} needed"));
            }

            return items;
        }
    }

    /// <summary>The row selected in the DataGrid; selecting a row fills the form for editing.</summary>
    public Player? SelectedPlayer
    {
        get => _selectedPlayer;
        set
        {
            if (SetProperty(ref _selectedPlayer, value) && value != null)
            {
                FullName = value.FullName;
                RatingText = value.Rating.ToString();
                FideIdText = value.FideId?.ToString() ?? string.Empty;
                Nationality = value.Nationality ?? string.Empty;
                SelectedTitle = value.Title;
                DateOfBirth = value.DateOfBirth;
            }

            OnPropertyChanged(nameof(SelectedRow));
        }
    }

    /// <summary>The selected DataGrid row (wraps <see cref="SelectedPlayer"/>).</summary>
    public PlayerRow? SelectedRow
    {
        get => Players.FirstOrDefault(r => r.Player == _selectedPlayer);
        set => SelectedPlayer = value?.Player;
    }

    private PlayerTitle _title;

    /// <summary>FIDE title chosen in the form (None = no title).</summary>
    public PlayerTitle SelectedTitle
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public IReadOnlyList<PlayerTitle> TitleOptions { get; } = Enum.GetValues<PlayerTitle>();

    public string FideIdText
    {
        get => _fideIdText;
        set => SetProperty(ref _fideIdText, value);
    }

    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value);
    }

    public string RatingText
    {
        get => _ratingText;
        set => SetProperty(ref _ratingText, value);
    }

    public string Nationality
    {
        get => _nationality;
        set => SetProperty(ref _nationality, value);
    }

    public DateTime? DateOfBirth
    {
        get => _dateOfBirth;
        set => SetProperty(ref _dateOfBirth, value);
    }

    public override void Refresh()
    {
        int? selectedId = SelectedPlayer?.Id;

        Players.Clear();
        if (Tournament != null)
        {
            foreach (Player player in Tournament.Players.OrderBy(p => p.Id))
            {
                Players.Add(new PlayerRow(player));
            }
        }

        _selectedPlayer = Players.FirstOrDefault(r => r.Player.Id == selectedId)?.Player;
        OnPropertyChanged(nameof(SelectedPlayer));
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(PlayerCountText));
        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(IsStarted));
        OnPropertyChanged(nameof(StartedText));
    }

    private void AddPlayer()
    {
        Tournament? tournament = Tournament;
        if (tournament == null || !TryReadRating(out int rating) || !TryReadFideId(out long? fideId))
        {
            return;
        }

        bool late = !tournament.IsSetup;
        if (late && !Dialogs.Confirm(
                $"Register \"{FullName.Trim()}\" as a late entry?\n\nThe player joins round {tournament.NextRoundNumber} " +
                "and scores 0 points for the rounds already played.",
                "Late entry"))
        {
            return;
        }

        if (ApplyChange(() => tournament.AddPlayer(FullName, rating, Nationality, DateOfBirth, fideId, SelectedTitle),
                late ? $"Late entry \"{FullName.Trim()}\" added for round {tournament.NextRoundNumber}." : $"Player \"{FullName.Trim()}\" added."))
        {
            ClearForm();
        }
    }

    private void UpdatePlayer()
    {
        Tournament? tournament = Tournament;
        Player? player = SelectedPlayer;
        if (tournament == null || player == null || !TryReadRating(out int rating) || !TryReadFideId(out long? fideId))
        {
            return;
        }

        ApplyChange(() => tournament.UpdatePlayer(player.Id, FullName, rating, Nationality, DateOfBirth, fideId, SelectedTitle),
            $"Player \"{FullName.Trim()}\" updated.");
    }

    private void RemovePlayer()
    {
        Tournament? tournament = Tournament;
        Player? player = SelectedPlayer;
        if (tournament == null || player == null)
        {
            return;
        }

        if (!Dialogs.Confirm($"Remove \"{player.FullName}\" from the tournament?", "Remove player"))
        {
            return;
        }

        if (ApplyChange(() => tournament.RemovePlayer(player.Id), $"Player \"{player.FullName}\" removed."))
        {
            ClearForm();
        }
    }

    private void WithdrawPlayer()
    {
        Tournament? tournament = Tournament;
        Player? player = SelectedPlayer;
        if (tournament == null || player == null)
        {
            return;
        }

        bool hasOpenGame = tournament.CurrentRound?.Matches.Any(m => !m.HasResult && m.Involves(player.Id)) == true;
        string message = $"Withdraw \"{player.FullName}\" from the tournament?\n\n" +
                         "The player will not be paired in the next rounds. Games already played still count." +
                         (hasOpenGame ? "\n\nThe player still has a game without result in the current round: enter it as a forfeit (-/+ or +/-)." : string.Empty);

        if (Dialogs.Confirm(message, "Withdraw player"))
        {
            ApplyChange(() => tournament.WithdrawPlayer(player.Id), $"\"{player.FullName}\" withdrawn.");
        }
    }

    private void ReinstatePlayer()
    {
        Tournament? tournament = Tournament;
        Player? player = SelectedPlayer;
        if (tournament != null && player != null)
        {
            ApplyChange(() => tournament.ReinstatePlayer(player.Id), $"The withdrawal of \"{player.FullName}\" was cancelled.");
        }
    }

    private bool TryReadFideId(out long? fideId)
    {
        if (Player.TryParseFideId(FideIdText, out fideId))
        {
            return true;
        }

        Dialogs.ShowError("The FIDE ID must contain digits only (at most 10). Leave it empty if the player has none.", "Invalid player");
        return false;
    }

    private void ClearForm()
    {
        _selectedPlayer = null;
        OnPropertyChanged(nameof(SelectedPlayer));
        FullName = string.Empty;
        RatingText = "0";
        FideIdText = string.Empty;
        Nationality = string.Empty;
        DateOfBirth = null;
        SelectedTitle = PlayerTitle.None;
    }

    private bool TryReadRating(out int rating)
    {
        if (TryParseNumber(RatingText, "The rating", out rating, out string? error))
        {
            return true;
        }

        Dialogs.ShowError(error + " Use 0 for an unrated player.", "Invalid player");
        return false;
    }
}

/// <summary>One line of the players table: the player and a readable status.</summary>
public class PlayerRow
{
    public PlayerRow(Player player)
    {
        Player = player;
    }

    public Player Player { get; }

    public string TitleText => Player.HasTitle ? Player.Title.ToString() : string.Empty;

    public string StatusText => Player.IsWithdrawn
        ? (Player.WithdrawnAfterRound == 0 ? "Withdrawn" : $"Withdrawn after R{Player.WithdrawnAfterRound}")
        : Player.JoinedRound > 1 ? $"Late entry (R{Player.JoinedRound})" : "Playing";
}
