using AImongUs.Server.Contracts;

namespace AImongUs.Server.Game;

/// <summary>One round's prompt and entries. Kept for the whole game so the AI can study earlier answers.</summary>
public sealed class Round(int number, ActivityKind kind, string prompt, QuizQuestion? quiz = null)
{
    public int Number { get; } = number;
    public ActivityKind Kind { get; } = kind;
    public string Prompt { get; } = prompt;
    /// <summary>Set for Quiz rounds.</summary>
    public QuizQuestion? Quiz { get; } = quiz;

    /// <summary>Entries keyed by player id. Order is shuffled when the Gallery opens.</summary>
    public Dictionary<string, Entry> Entries { get; } = [];
    public List<Entry> GalleryOrder { get; set; } = [];

    /// <summary>
    /// Draw rounds: each player's latest canvas, autosaved after every stroke, keyed by player id.
    /// When the Activity ends, these become entries so unsubmitted drawings still count.
    /// </summary>
    public Dictionary<string, DrawingDto> DrawingDrafts { get; } = [];

    /// <summary>Ballots keyed by voter id. Hidden until Reveal.</summary>
    public Dictionary<string, Ballot> Votes { get; } = [];

    /// <summary>Set when the Vote phase ends.</summary>
    public RevealResult? Result { get; set; }
}

/// <param name="SuspectId">Who the voter thinks is the AI, or null to skip. Always null for ghosts.</param>
/// <param name="BestEntryId">The entry the voter liked best, or null.</param>
public sealed record Ballot(string? SuspectId, string? BestEntryId);

public sealed record RevealResult(
    string? EjectedPlayerId,
    bool EjectedWasAi,
    IReadOnlyDictionary<string, int> SuspectVotes,
    int Skips,
    IReadOnlyDictionary<string, int> BestEntryVotes,
    /// <summary>Points earned this round, by player id. Private: each player only ever sees their own.</summary>
    IReadOnlyDictionary<string, List<ScoreLine>> Points);

public sealed class Entry
{
    public required string Id { get; init; }
    public required string PlayerId { get; init; }
    public required string Text { get; set; }
    /// <summary>Draw rounds only.</summary>
    public DrawingDto? Drawing { get; set; }
    /// <summary>Quiz rounds only: whether the answer was right.</summary>
    public bool? IsCorrect { get; set; }
}
