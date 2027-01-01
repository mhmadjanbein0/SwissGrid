using SwissGrid.Core.Enums;

namespace SwissGrid.Infrastructure.Persistence;

// Data Transfer Objects (DTOs): simple classes that describe exactly what is written
// in the JSON file. They are separate from the domain models so that:
//   * the domain models can keep private setters and validation (encapsulation);
//   * the file format is explicit and versioned (SchemaVersion);
//   * storage code never leaks into the domain layer.
// Calculated values (points, Buchholz, standings, round status) are NOT saved:
// they are recalculated from the match results after loading.

/// <summary>Root object of the JSON file.</summary>
public class TournamentFileDto
{
    /// <summary>Version of the file format, used for future migrations.</summary>
    public int SchemaVersion { get; set; }

    public string? Application { get; set; }

    public DateTime SavedAt { get; set; }

    public TournamentDto? Tournament { get; set; }
}

public class TournamentDto
{
    public Guid Id { get; set; }

    public string? Name { get; set; }

    public string? Location { get; set; }

    public DateTime StartDate { get; set; }

    public int NumberOfRounds { get; set; }

    /// <summary>SwissGrid 2.1: rematches allowed as a last resort. Missing in older files = false.</summary>
    public bool AllowRematches { get; set; }

    /// <summary>Rematches were switched on after the start. Missing in older files = false (chosen before the start).</summary>
    public bool RematchesEnabledDuringPlay { get; set; }

    public TournamentStatus Status { get; set; }

    public List<PlayerDto>? Players { get; set; }

    public List<RoundDto>? Rounds { get; set; }

    /// <summary>Format 3: organizer, arbiters, time control, end date. Missing in older files = empty.</summary>
    public string? Organizer { get; set; }

    public string? ChiefArbiter { get; set; }

    public string? DeputyArbiter { get; set; }

    public string? TimeControl { get; set; }

    public DateTime? EndDate { get; set; }

    /// <summary>Format 2: the winner chosen by the arbiter when first place stayed shared.</summary>
    public int? PlayoffWinnerId { get; set; }
}

public class PlayerDto
{
    public int Id { get; set; }

    public string? FullName { get; set; }

    public int Rating { get; set; }

    public string? Nationality { get; set; }

    public DateTime? DateOfBirth { get; set; }

    /// <summary>Format 2: optional FIDE ID.</summary>
    public long? FideId { get; set; }

    /// <summary>Format 3: FIDE title (GM, IM...). Missing in older files = None.</summary>
    public PlayerTitle Title { get; set; }

    /// <summary>Format 2: first round of a late entry (missing in format 1 = round 1).</summary>
    public int? JoinedRound { get; set; }

    /// <summary>Format 2: last round played before withdrawing; null = still playing.</summary>
    public int? WithdrawnAfterRound { get; set; }
}

public class RoundDto
{
    public int Number { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<MatchDto>? Matches { get; set; }
}

public class MatchDto
{
    public int BoardNumber { get; set; }

    public int WhitePlayerId { get; set; }

    public int? BlackPlayerId { get; set; }

    public bool IsBye { get; set; }

    public MatchResult Result { get; set; }
}
