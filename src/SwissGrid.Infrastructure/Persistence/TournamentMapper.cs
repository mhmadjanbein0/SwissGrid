using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;

namespace SwissGrid.Infrastructure.Persistence;

/// <summary>
/// Converts between the domain model and the DTOs written to the JSON file.
/// Loading goes through <see cref="Tournament.Restore"/>, which re-checks every
/// tournament rule, so invalid data is never used.
/// </summary>
public static class TournamentMapper
{
    public static TournamentDto ToDto(Tournament tournament)
    {
        return new TournamentDto
        {
            Id = tournament.Id,
            Name = tournament.Name,
            Location = tournament.Location,
            StartDate = tournament.StartDate,
            NumberOfRounds = tournament.NumberOfRounds,
            AllowRematches = tournament.AllowRematches,
            RematchesEnabledDuringPlay = tournament.RematchesEnabledDuringPlay,
            Status = tournament.Status,
            Organizer = tournament.Info.Organizer,
            ChiefArbiter = tournament.Info.ChiefArbiter,
            DeputyArbiter = tournament.Info.DeputyArbiter,
            TimeControl = tournament.Info.TimeControl,
            EndDate = tournament.Info.EndDate,
            Players = tournament.Players.Select(p => new PlayerDto
            {
                Id = p.Id,
                FullName = p.FullName,
                Rating = p.Rating,
                Nationality = p.Nationality,
                DateOfBirth = p.DateOfBirth,
                FideId = p.FideId,
                Title = p.Title,
                JoinedRound = p.JoinedRound,
                WithdrawnAfterRound = p.WithdrawnAfterRound
            }).ToList(),
            PlayoffWinnerId = tournament.PlayoffWinnerId,
            Rounds = tournament.Rounds.Select(r => new RoundDto
            {
                Number = r.Number,
                CreatedAt = r.CreatedAt,
                Matches = r.Matches.Select(m => new MatchDto
                {
                    BoardNumber = m.BoardNumber,
                    WhitePlayerId = m.WhitePlayerId,
                    BlackPlayerId = m.BlackPlayerId,
                    IsBye = m.IsBye,
                    Result = m.Result
                }).ToList()
            }).ToList()
        };
    }

    /// <summary>
    /// Rebuilds and validates a tournament.
    /// </summary>
    /// <exception cref="TournamentStorageException">The data is incomplete or breaks a rule.</exception>
    public static Tournament FromDto(TournamentDto dto) => FromDto(dto, dto.Id, dto.Name);

    /// <summary>
    /// Same as <see cref="FromDto(TournamentDto)"/>, with another ID and name: used to import a
    /// tournament as a copy when the library already holds one with the same ID.
    /// </summary>
    public static Tournament FromDto(TournamentDto dto, Guid id, string? name)
    {
        try
        {
            if (dto.Players == null)
            {
                throw new TournamentRuleException("The player list is missing.");
            }

            if (!Enum.IsDefined(dto.Status))
            {
                throw new TournamentRuleException("The tournament status is not valid.");
            }

            List<Player> players = dto.Players.Select(ToPlayer).ToList();
            List<Round> rounds = (dto.Rounds ?? new List<RoundDto>()).Select(ToRound).ToList();

            var info = TournamentInfo.Create(dto.Organizer, dto.ChiefArbiter, dto.DeputyArbiter, dto.TimeControl,
                dto.EndDate);

            return Tournament.Restore(
                id,
                name ?? string.Empty,
                dto.Location,
                dto.StartDate,
                dto.NumberOfRounds,
                dto.Status,
                players,
                rounds,
                dto.PlayoffWinnerId,
                dto.AllowRematches,
                info,
                dto.RematchesEnabledDuringPlay);
        }
        catch (TournamentRuleException ex)
        {
            throw new TournamentStorageException("The saved tournament contains invalid data: " + ex.Message, ex);
        }
    }

    private static Player ToPlayer(PlayerDto? dto)
    {
        if (dto == null)
        {
            throw new TournamentRuleException("A player entry is empty.");
        }

        if (!Enum.IsDefined(dto.Title))
        {
            throw new TournamentRuleException($"Player {dto.Id}: unknown title.");
        }

        // Older files have no FIDE ID, late entries, withdrawals or title: the defaults apply.
        return Player.Restore(dto.Id, dto.FullName ?? string.Empty, dto.Rating, dto.Nationality, dto.DateOfBirth,
            dto.FideId, dto.JoinedRound ?? 1, dto.WithdrawnAfterRound, dto.Title);
    }

    private static Round ToRound(RoundDto? dto)
    {
        if (dto == null || dto.Matches == null)
        {
            throw new TournamentRuleException("A round entry or its match list is missing.");
        }

        List<Match> matches = dto.Matches.Select(m => ToMatch(dto.Number, m)).ToList();
        return new Round(dto.Number, matches, dto.CreatedAt);
    }

    private static Match ToMatch(int roundNumber, MatchDto? dto)
    {
        if (dto == null)
        {
            throw new TournamentRuleException($"Round {roundNumber} contains an empty match entry.");
        }

        if (!Enum.IsDefined(dto.Result))
        {
            throw new TournamentRuleException($"Round {roundNumber}, board {dto.BoardNumber}: unknown result.");
        }

        bool looksLikeBye = dto.BlackPlayerId == null;
        if (dto.IsBye != looksLikeBye)
        {
            throw new TournamentRuleException(
                $"Round {roundNumber}, board {dto.BoardNumber}: a bye must have no black player (and only a bye).");
        }

        if (dto.IsBye)
        {
            if (dto.Result != MatchResult.Bye)
            {
                throw new TournamentRuleException($"Round {roundNumber}, board {dto.BoardNumber}: a bye must have the result 'Bye'.");
            }

            return Match.CreateBye(roundNumber, dto.BoardNumber, dto.WhitePlayerId);
        }

        Match match = Match.CreateGame(roundNumber, dto.BoardNumber, dto.WhitePlayerId, dto.BlackPlayerId!.Value);
        if (dto.Result != MatchResult.None)
        {
            match.SetResult(dto.Result); // rejects 'Bye' on a real game
        }

        return match;
    }
}
