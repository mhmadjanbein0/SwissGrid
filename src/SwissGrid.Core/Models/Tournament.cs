using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;

namespace SwissGrid.Core.Models;

/// <summary>
/// The tournament: the root object of the domain model.
///
/// Composition: the tournament owns its players and its rounds (and each round owns
/// its matches). Outside code can read them through read-only lists but can only
/// change them through the methods of this class.
///
/// Encapsulation: every method checks the current <see cref="Status"/> first, so the
/// tournament can only move Setup -> InProgress -> Completed, registration is locked
/// after the start, and a new round can only be added when the previous one is complete.
/// </summary>
public class Tournament
{
    public const int MinRounds = 1;
    public const int MaxRounds = 20;
    public const int MaxNameLength = 100;
    public const int MaxLocationLength = 100;

    private readonly List<Player> _players = new();
    private readonly List<Round> _rounds = new();

    /// <summary>Creates a brand-new tournament in the Setup state.</summary>
    public Tournament(string name, string? location, DateTime startDate, int numberOfRounds, bool allowRematches = false)
        : this(Guid.NewGuid())
    {
        UpdateDetails(name, location, startDate, numberOfRounds, allowRematches);
    }

    private Tournament(Guid id)
    {
        Id = id;
        Status = TournamentStatus.Setup;
        Name = string.Empty;
        PlayoffWinnerId = null;
        Info = TournamentInfo.Empty;
    }

    public Guid Id { get; }

    public string Name { get; private set; }

    public string? Location { get; private set; }

    public DateTime StartDate { get; private set; }

    public int NumberOfRounds { get; private set; }

    /// <summary>Organizer, arbiters, time control and end date (information only).</summary>
    public TournamentInfo Info { get; private set; }

    /// <summary>
    /// Small-tournament option. When true, two players may meet again (and a player may get
    /// a second bye), but ONLY when no pairing without it exists. Off by default, so a
    /// normal Swiss tournament still never has a rematch.
    /// </summary>
    public bool AllowRematches { get; private set; }

    /// <summary>
    /// True when <see cref="AllowRematches"/> was off at the start and was switched on during the
    /// tournament (see <see cref="EnableRematches"/>). It was then an emergency for this event
    /// only, so <see cref="CreateCopy"/> does not pass it on.
    /// </summary>
    public bool RematchesEnabledDuringPlay { get; private set; }

    public TournamentStatus Status { get; private set; }

    public IReadOnlyList<Player> Players => _players;

    public IReadOnlyList<Round> Rounds => _rounds;

    /// <summary>The most recently generated round, or null before round 1.</summary>
    public Round? CurrentRound => _rounds.LastOrDefault();

    /// <summary>
    /// Minimum number of players needed to start. Without rematches every player must be
    /// able to meet a different opponent (or receive their only bye) in every round, so we
    /// need at least one more player than the number of rounds. With rematches allowed,
    /// 2 players are enough.
    /// </summary>
    public int MinimumPlayers => AllowRematches ? 2 : Math.Max(2, NumberOfRounds + 1);

    public bool IsSetup => Status == TournamentStatus.Setup;

    /// <summary>
    /// The winner chosen by the arbiter (play-off or drawing of lots) when first place is
    /// still shared after every tie-break. Null when not needed or not decided yet.
    /// </summary>
    public int? PlayoffWinnerId { get; private set; }

    /// <summary>True when a late entry can still be registered (a round is left to join).</summary>
    public bool CanAddLateEntry => Status == TournamentStatus.InProgress && NextRoundNumber <= NumberOfRounds;

    /// <summary>True when players can be added: during setup, or as a late entry.</summary>
    public bool CanAddPlayers => IsSetup || CanAddLateEntry;

    /// <summary>Players who must be paired in the given round (late entries and withdrawals respected).</summary>
    public IReadOnlyList<Player> GetActivePlayers(int roundNumber) =>
        _players.Where(p => p.IsActiveIn(roundNumber)).ToList();

    // ------------------------------------------------------------------
    // Setup: details and player registration
    // ------------------------------------------------------------------

    /// <summary>Changes the tournament details. Allowed only in the Setup state.</summary>
    public void UpdateDetails(string name, string? location, DateTime startDate, int numberOfRounds,
                              bool allowRematches = false)
    {
        EnsureSetup("The tournament details");

        string cleanName = (name ?? string.Empty).Trim();
        string? cleanLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();

        if (cleanName.Length == 0)
        {
            throw new TournamentRuleException("The tournament name is required.");
        }

        if (cleanName.Length > MaxNameLength)
        {
            throw new TournamentRuleException($"The tournament name cannot be longer than {MaxNameLength} characters.");
        }

        if (cleanLocation != null && cleanLocation.Length > MaxLocationLength)
        {
            throw new TournamentRuleException($"The location cannot be longer than {MaxLocationLength} characters.");
        }

        if (startDate.Year < 1900 || startDate.Year > 2100)
        {
            throw new TournamentRuleException("Please enter a realistic start date.");
        }

        if (numberOfRounds < MinRounds || numberOfRounds > MaxRounds)
        {
            throw new TournamentRuleException($"The number of rounds must be between {MinRounds} and {MaxRounds}.");
        }

        Name = cleanName;
        Location = cleanLocation;
        StartDate = startDate.Date;
        NumberOfRounds = numberOfRounds;
        AllowRematches = allowRematches;
    }

    /// <summary>
    /// Allows rematches from now on. Unlike the other rules this can be done during the
    /// tournament: with few players, a round may have no pairing left without a rematch, and
    /// the tournament could otherwise never be finished.
    /// </summary>
    public void EnableRematches()
    {
        EnsureNotCompleted("The rematch rule");
        if (AllowRematches)
        {
            return;
        }

        AllowRematches = true;
        RematchesEnabledDuringPlay = !IsSetup;
    }

    /// <summary>
    /// Changes the organizer, arbiters, time control and end date. Unlike the details above,
    /// this is information only, so it can still be changed while the tournament is played.
    /// </summary>
    public void UpdateInfo(TournamentInfo info)
    {
        EnsureNotCompleted("The tournament information");
        ArgumentNullException.ThrowIfNull(info);

        if (info.EndDate != null && info.EndDate < StartDate)
        {
            throw new TournamentRuleException("The end date cannot be before the start date.");
        }

        Info = info;
    }

    /// <summary>
    /// A new tournament in the Setup state with the same details, information and players
    /// (without their results). Useful for a club that runs the same event every month.
    /// Rematches are allowed in the copy only when that was chosen before the start.
    /// </summary>
    public Tournament CreateCopy(string name)
    {
        var copy = new Tournament(name, Location, StartDate, NumberOfRounds,
            AllowRematches && !RematchesEnabledDuringPlay)
        {
            Info = Info
        };

        foreach (Player p in _players)
        {
            copy.AddPlayer(p.FullName, p.Rating, p.Nationality, p.DateOfBirth, p.FideId, p.Title);
        }

        return copy;
    }

    /// <summary>
    /// Registers a new player and gives them the next free ID.
    /// During setup the player plays from round 1. After the start this is a LATE ENTRY:
    /// the player joins the next round to be generated and scores 0 for the rounds missed.
    /// Duplicate policy: two players cannot have the same full name (case-insensitive)
    /// or the same FIDE ID.
    /// </summary>
    public Player AddPlayer(string fullName, int rating, string? nationality = null, DateTime? dateOfBirth = null,
                            long? fideId = null, PlayerTitle title = PlayerTitle.None)
    {
        if (!CanAddPlayers)
        {
            throw new TournamentRuleException(Status == TournamentStatus.InProgress
                ? "All rounds have already been generated: a late entry is no longer possible."
                : "Player registration is closed because the tournament is completed.");
        }

        int newId = _players.Count == 0 ? 1 : _players.Max(p => p.Id) + 1;
        var player = new Player(newId, fullName, rating, nationality, dateOfBirth, fideId, title);
        EnsureNameIsUnique(player.FullName, ignorePlayerId: null);
        EnsureFideIdIsUnique(player.FideId, ignorePlayerId: null);

        if (!IsSetup)
        {
            player.SetJoinedRound(NextRoundNumber);
        }

        _players.Add(player);
        return player;
    }

    /// <summary>
    /// Corrects a player's information (e.g. a typo in the name or the FIDE ID).
    /// Allowed until the tournament is completed; it never changes past results.
    /// </summary>
    public void UpdatePlayer(int playerId, string fullName, int rating, string? nationality, DateTime? dateOfBirth,
                             long? fideId = null, PlayerTitle title = PlayerTitle.None)
    {
        EnsureNotCompleted("Player information");

        Player player = GetPlayer(playerId);
        EnsureNameIsUnique((fullName ?? string.Empty).Trim(), ignorePlayerId: playerId);
        EnsureFideIdIsUnique(fideId, ignorePlayerId: playerId);
        player.Update(fullName!, rating, nationality, dateOfBirth, fideId, title);
    }

    /// <summary>
    /// Deletes a player. Allowed during setup, and after the start only for a late entry
    /// who has not been paired yet (a player with games must be withdrawn instead).
    /// </summary>
    public void RemovePlayer(int playerId)
    {
        Player player = GetPlayer(playerId);

        if (!IsSetup && !(Status == TournamentStatus.InProgress && player.JoinedRound > _rounds.Count))
        {
            throw new TournamentRuleException(Status == TournamentStatus.Completed
                ? "The tournament is completed and is now read-only."
                : $"{player.FullName} has already been paired, so the player cannot be deleted. Use \"Withdraw\" instead.");
        }

        _players.Remove(player);
    }

    /// <summary>
    /// Withdraws a player during the tournament: they are not paired in the next rounds,
    /// and the games they already played still count for everybody.
    /// If the player still has a game without result in the current round, the arbiter
    /// enters it normally (usually a forfeit).
    /// </summary>
    public void WithdrawPlayer(int playerId)
    {
        if (Status != TournamentStatus.InProgress)
        {
            throw new TournamentRuleException(IsSetup
                ? "Before the start a player is simply deleted, not withdrawn."
                : "The tournament is completed and is now read-only.");
        }

        Player player = GetPlayer(playerId);
        if (player.IsWithdrawn)
        {
            throw new TournamentRuleException($"{player.FullName} has already withdrawn.");
        }

        player.SetWithdrawnAfterRound(_rounds.Count);
    }

    /// <summary>
    /// Cancels a withdrawal made by mistake. Possible only if no round was generated since.
    /// </summary>
    public void ReinstatePlayer(int playerId)
    {
        EnsureNotCompleted("A withdrawal");

        Player player = GetPlayer(playerId);
        if (!player.IsWithdrawn)
        {
            throw new TournamentRuleException($"{player.FullName} has not withdrawn.");
        }

        if (player.WithdrawnAfterRound != _rounds.Count)
        {
            throw new TournamentRuleException(
                $"{player.FullName} has already missed a round since the withdrawal, so it cannot be cancelled.");
        }

        player.SetWithdrawnAfterRound(null);
    }

    public Player GetPlayer(int playerId)
    {
        return _players.FirstOrDefault(p => p.Id == playerId)
            ?? throw new TournamentRuleException($"There is no player with ID {playerId} in this tournament.");
    }

    // ------------------------------------------------------------------
    // Starting the tournament
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns the reasons why the tournament cannot start yet (empty list = ready).
    /// </summary>
    public IReadOnlyList<string> GetStartProblems()
    {
        var problems = new List<string>();

        if (Status != TournamentStatus.Setup)
        {
            problems.Add("The tournament has already been started.");
            return problems;
        }

        if (_players.Count < MinimumPlayers)
        {
            problems.Add($"At least {MinimumPlayers} players are needed for {NumberOfRounds} round(s); " +
                         $"{_players.Count} registered.");
        }

        return problems;
    }

    /// <summary>
    /// Locks registration and configuration. The UI must ask the user for
    /// confirmation before calling this method.
    /// </summary>
    public void Start()
    {
        IReadOnlyList<string> problems = GetStartProblems();
        if (problems.Count > 0)
        {
            throw new TournamentRuleException("The tournament cannot start: " + string.Join(" ", problems));
        }

        Status = TournamentStatus.InProgress;
    }

    // ------------------------------------------------------------------
    // Rounds
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns why the next round cannot be generated, or null if it can.
    /// </summary>
    public string? GetNextRoundProblem()
    {
        return Status switch
        {
            TournamentStatus.Setup => "Start the tournament before generating rounds.",
            TournamentStatus.Completed => "The tournament is completed. No more rounds can be generated.",
            _ when _rounds.Count >= NumberOfRounds =>
                $"All {NumberOfRounds} rounds have already been generated.",
            _ when CurrentRound != null && !CurrentRound.IsComplete =>
                $"Round {CurrentRound.Number} is not complete yet: {CurrentRound.MissingResultCount} result(s) missing.",
            _ when GetActivePlayers(NextRoundNumber).Count < 2 =>
                $"Fewer than 2 players are still in the tournament: round {NextRoundNumber} cannot be paired.",
            _ => null
        };
    }

    public bool CanGenerateNextRound => GetNextRoundProblem() == null;

    public int NextRoundNumber => _rounds.Count + 1;

    /// <summary>
    /// Adds a round produced by the pairing engine (or loaded from a file).
    /// This is the last safety net: whatever created the round, it is rejected if it
    /// breaks a rule (missing player, unknown player, rematch, second bye...).
    /// </summary>
    public void AddRound(Round round)
    {
        string? problem = GetNextRoundProblem();
        if (problem != null)
        {
            throw new TournamentRuleException(problem);
        }

        if (round.Number != NextRoundNumber)
        {
            throw new TournamentRuleException($"Expected round {NextRoundNumber} but received round {round.Number}.");
        }

        ValidateRoundAgainstHistory(round);
        _rounds.Add(round);
    }

    /// <summary>
    /// Enters or corrects a game result, in ANY round, while the tournament is in progress.
    ///
    /// Correcting an older round (e.g. the arbiter entered a wrong result) recalculates the
    /// points and tie-breaks immediately. The pairings of later rounds are NOT changed: they
    /// were correct with the information available at that time (same as Swiss-Manager).
    /// After the tournament is completed, no result can be changed.
    /// </summary>
    public void RecordResult(int roundNumber, int boardNumber, MatchResult result)
    {
        if (Status == TournamentStatus.Setup)
        {
            throw new TournamentRuleException("The tournament has not started yet.");
        }

        if (Status == TournamentStatus.Completed)
        {
            throw new TournamentRuleException("The tournament is completed and is now read-only.");
        }

        Round round = GetRound(roundNumber);
        round.GetMatch(boardNumber).SetResult(result);
    }

    // ------------------------------------------------------------------
    // Completing the tournament
    // ------------------------------------------------------------------

    public string? GetCompleteProblem()
    {
        if (Status != TournamentStatus.InProgress)
        {
            return Status == TournamentStatus.Setup
                ? "The tournament has not started yet."
                : "The tournament is already completed.";
        }

        if (_rounds.Count < NumberOfRounds && !IsStoppedEarly)
        {
            return $"Only {_rounds.Count} of {NumberOfRounds} rounds have been played.";
        }

        if (!CurrentRound!.IsComplete)
        {
            return $"Round {CurrentRound.Number} still has {CurrentRound.MissingResultCount} missing result(s).";
        }

        return null;
    }

    public bool CanComplete => GetCompleteProblem() == null;

    /// <summary>
    /// True when rounds are left but fewer than 2 players are still in the tournament (the
    /// others withdrew). No round can be paired anymore, so it may be finished early.
    /// </summary>
    public bool IsStoppedEarly => Status == TournamentStatus.InProgress &&
        _rounds.Count > 0 && _rounds.Count < NumberOfRounds && GetActivePlayers(NextRoundNumber).Count < 2;

    public Round GetRound(int roundNumber)
    {
        return _rounds.FirstOrDefault(r => r.Number == roundNumber)
            ?? throw new TournamentRuleException($"Round {roundNumber} does not exist.");
    }

    /// <summary>
    /// Closes the tournament after the last round (or earlier, see <see cref="IsStoppedEarly"/>). From now on it is read-only.
    /// The UI must ask the user for confirmation before calling this method.
    /// </summary>
    public void Complete()
    {
        string? problem = GetCompleteProblem();
        if (problem != null)
        {
            throw new TournamentRuleException(problem);
        }

        Status = TournamentStatus.Completed;
    }

    /// <summary>
    /// Records the arbiter's decision (play-off game or drawing of lots) when first place is
    /// still shared after every tie-break. Allowed only after the tournament is completed,
    /// because then the results can no longer change. Pass null to cancel the decision.
    /// </summary>
    public void SetPlayoffWinner(int? playerId)
    {
        if (Status != TournamentStatus.Completed)
        {
            throw new TournamentRuleException("The winner can be decided by the arbiter only after the tournament is finished.");
        }

        if (playerId != null)
        {
            IReadOnlyList<int> tied = new Standings.StandingsCalculator().GetTiedForFirst(this);
            if (tied.Count < 2)
            {
                throw new TournamentRuleException("First place is not shared: there is nothing for the arbiter to decide.");
            }

            if (!tied.Contains(playerId.Value))
            {
                throw new TournamentRuleException("The arbiter can only choose one of the players tied for first place.");
            }
        }

        PlayoffWinnerId = playerId;
    }

    // ------------------------------------------------------------------
    // Derived information
    // ------------------------------------------------------------------

    /// <summary>
    /// Builds the tournament history of every player (points, opponents, colours, bye)
    /// from the recorded matches. Nothing is cached: the result is always up to date.
    /// </summary>
    public IReadOnlyList<TournamentParticipant> GetParticipants()
    {
        var participants = _players.ToDictionary(p => p.Id, p => new TournamentParticipant(p));

        foreach (Match match in _rounds.SelectMany(r => r.Matches))
        {
            participants[match.WhitePlayerId].AddMatch(match);
            if (match.BlackPlayerId != null)
            {
                participants[match.BlackPlayerId.Value].AddMatch(match);
            }
        }

        return participants.Values.ToList();
    }

    /// <summary>
    /// True when the two players of this game already met in an earlier round
    /// (possible only when <see cref="AllowRematches"/> is on).
    /// </summary>
    public bool IsRematch(Match match)
    {
        if (match.IsBye)
        {
            return false;
        }

        return _rounds.Where(r => r.Number < match.RoundNumber)
            .SelectMany(r => r.Matches)
            .Any(m => m.Involves(match.WhitePlayerId) && m.Involves(match.BlackPlayerId!.Value));
    }

    /// <summary>True when this bye is not the player's first one.</summary>
    public bool IsSecondBye(Match match)
    {
        if (!match.IsBye)
        {
            return false;
        }

        return _rounds.Where(r => r.Number < match.RoundNumber)
            .SelectMany(r => r.Matches)
            .Any(m => m.IsBye && m.WhitePlayerId == match.WhitePlayerId);
    }

    // ------------------------------------------------------------------
    // Restoring a saved tournament
    // ------------------------------------------------------------------

    /// <summary>
    /// Rebuilds a tournament from saved data (used by the storage layer).
    ///
    /// The data is not trusted: the tournament is replayed through the normal methods
    /// (add players, start, add rounds, complete), so every rule is checked again and a
    /// corrupted or hand-edited file is rejected with a <see cref="TournamentRuleException"/>.
    /// </summary>
    public static Tournament Restore(
        Guid id,
        string name,
        string? location,
        DateTime startDate,
        int numberOfRounds,
        TournamentStatus status,
        IEnumerable<Player> players,
        IEnumerable<Round> rounds,
        int? playoffWinnerId = null,
        bool allowRematches = false,
        TournamentInfo? info = null,
        bool rematchesEnabledDuringPlay = false)
    {
        // Switched on during the tournament: start without rematches, then switch them on again.
        bool enableAfterStart = allowRematches && rematchesEnabledDuringPlay && status != TournamentStatus.Setup;

        var tournament = new Tournament(id);
        tournament.UpdateDetails(name, location, startDate, numberOfRounds, allowRematches && !enableAfterStart);
        if (info != null)
        {
            tournament.UpdateInfo(info);
        }

        foreach (Player player in players)
        {
            if (tournament._players.Any(p => p.Id == player.Id))
            {
                throw new TournamentRuleException($"Two players share the ID {player.Id}.");
            }

            tournament.EnsureNameIsUnique(player.FullName, ignorePlayerId: null);
            tournament.EnsureFideIdIsUnique(player.FideId, ignorePlayerId: null);
            tournament._players.Add(player);
        }

        List<Round> roundList = rounds.OrderBy(r => r.Number).ToList();

        foreach (Player player in tournament._players)
        {
            if (player.JoinedRound > roundList.Count + 1 || player.WithdrawnAfterRound > roundList.Count)
            {
                throw new TournamentRuleException($"{player.FullName}: the late-entry or withdrawal round is not valid.");
            }
        }

        if (status == TournamentStatus.Setup)
        {
            if (roundList.Count > 0)
            {
                throw new TournamentRuleException("A tournament in the Setup state cannot contain rounds.");
            }

            if (tournament._players.Any(p => p.JoinedRound != 1 || p.IsWithdrawn))
            {
                throw new TournamentRuleException("A tournament in the Setup state cannot contain late entries or withdrawals.");
            }

            return tournament;
        }

        tournament.Start();
        if (enableAfterStart)
        {
            tournament.EnableRematches();
        }

        foreach (Round round in roundList)
        {
            tournament.AddRound(round);
        }

        if (status == TournamentStatus.Completed)
        {
            tournament.Complete();
            if (playoffWinnerId != null)
            {
                tournament.SetPlayoffWinner(playoffWinnerId);
            }
        }
        else if (playoffWinnerId != null)
        {
            throw new TournamentRuleException("Only a completed tournament can have an arbiter-decided winner.");
        }

        return tournament;
    }

    // ------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------

    private void EnsureSetup(string whatIsLocked)
    {
        if (Status != TournamentStatus.Setup)
        {
            throw new TournamentRuleException(
                $"{whatIsLocked} cannot be changed because the tournament has already started.");
        }
    }

    private void EnsureNotCompleted(string whatIsLocked)
    {
        if (Status == TournamentStatus.Completed)
        {
            throw new TournamentRuleException($"{whatIsLocked} cannot be changed because the tournament is completed.");
        }
    }

    private void EnsureFideIdIsUnique(long? fideId, int? ignorePlayerId)
    {
        if (fideId == null)
        {
            return;
        }

        Player? other = _players.FirstOrDefault(p => p.Id != ignorePlayerId && p.FideId == fideId);
        if (other != null)
        {
            throw new TournamentRuleException($"The FIDE ID {fideId} is already used by {other.FullName}.");
        }
    }

    private void EnsureNameIsUnique(string fullName, int? ignorePlayerId)
    {
        bool duplicate = _players.Any(p =>
            p.Id != ignorePlayerId &&
            string.Equals(p.FullName, fullName, StringComparison.OrdinalIgnoreCase));

        if (duplicate)
        {
            throw new TournamentRuleException($"A player named \"{fullName}\" is already registered.");
        }
    }

    private void ValidateRoundAgainstHistory(Round round)
    {
        var registeredIds = _players.Select(p => p.Id).ToHashSet();
        var activeIds = GetActivePlayers(round.Number).Select(p => p.Id).ToHashSet();
        var pairedIds = round.GetPlayerIds().ToHashSet();

        foreach (int id in pairedIds)
        {
            if (!registeredIds.Contains(id))
            {
                throw new TournamentRuleException($"Round {round.Number} contains an unknown player (ID {id}).");
            }

            if (!activeIds.Contains(id))
            {
                throw new TournamentRuleException(
                    $"Round {round.Number} pairs {GetPlayer(id).FullName}, who is withdrawn or has not joined yet.");
            }
        }

        if (pairedIds.Count != activeIds.Count)
        {
            throw new TournamentRuleException($"Round {round.Number} must pair every active player exactly once.");
        }

        bool needsBye = activeIds.Count % 2 == 1;
        if (needsBye != (round.ByeMatch != null))
        {
            throw new TournamentRuleException(needsBye
                ? $"Round {round.Number} needs exactly one bye because the number of players is odd."
                : $"Round {round.Number} cannot have a bye because the number of players is even.");
        }

        var participants = GetParticipants().ToDictionary(p => p.PlayerId);

        foreach (Match match in round.Matches)
        {
            TournamentParticipant white = participants[match.WhitePlayerId];

            if (match.IsBye)
            {
                if (white.HasReceivedBye && !AllowRematches)
                {
                    throw new TournamentRuleException(
                        $"{white.Player.FullName} already received a bye; a player can receive only one bye.");
                }

                continue;
            }

            if (white.HasPlayed(match.BlackPlayerId!.Value) && !AllowRematches)
            {
                TournamentParticipant black = participants[match.BlackPlayerId.Value];
                throw new TournamentRuleException(
                    $"{white.Player.FullName} and {black.Player.FullName} have already played each other.");
            }
        }
    }
}
