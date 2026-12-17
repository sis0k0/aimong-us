namespace AImongUs.Server.Contracts;

// Keep in sync with client/src/app/core/contracts.ts.
// Enums are serialized as strings; properties as camelCase.

public enum GamePhase
{
    Lobby,
    /// <summary>Between Lobby and round 1: each player learns their role, the rounds and the goal.</summary>
    Briefing,
    Activity,
    Gallery,
    Meeting,
    Vote,
    Reveal,
    GameOver
}

/// <summary>What players do in a round's Activity phase.</summary>
public enum ActivityKind
{
    Draw,
    Write,
    Quiz
}

/// <summary>A human's secret role. AIs aren't given one.</summary>
public enum PlayerRole
{
    Crew,
    /// <summary>A human on the AIs' side: knows who they are, scores when an honest human is ejected.</summary>
    Traitor
}

/// <summary>
/// One pen stroke. Points are flattened [x0, y0, x1, y1, ...] on a canvas
/// <see cref="DrawingLimits.Width"/> x <see cref="DrawingLimits.Height"/>, origin top-left.
/// </summary>
public record StrokeDto(string Color, int Width, IReadOnlyList<int> Points);

public record DrawingDto(IReadOnlyList<StrokeDto> Strokes);

public static class DrawingLimits
{
    public const int Width = 1000;
    public const int Height = 750;
    public const int MaxStrokes = 300;
    public const int MaxPoints = 6000;
    public const int MinStrokeWidth = 2;
    public const int MaxStrokeWidth = 40;

    /// <summary>Pen colors. Keep in sync with PALETTE in client/src/app/core/drawing.ts.</summary>
    public static readonly string[] Palette =
        ["#1d1d1f", "#e5484d", "#3e63dd", "#30a46c", "#ffc53d", "#f76b15", "#8e4ec6", "#ffffff"];
}

/// <summary>What other players can see about a player. Never includes real names or roles.</summary>
/// <param name="Color">Null in the Lobby: colors are dealt to everyone, AIs included, when the game starts.</param>
/// <param name="IsHost">Only sent in the Lobby and at Game Over; the host is always human.</param>
/// <param name="HasSubmitted">True once the player has acted in the current phase: answered in Activity, voted in Vote.</param>
public record PlayerDto(string Id, string? Color, bool IsHost, bool IsGhost, bool HasSubmitted);

/// <summary>An answer shown in the Gallery. Identified by color through PlayerId.</summary>
/// <param name="Text">The answer; empty for drawings.</param>
/// <param name="Drawing">Draw rounds only.</param>
/// <param name="IsCorrect">Quiz rounds only: whether the answer was right. Null otherwise.</param>
public record EntryDto(string Id, string PlayerId, string Text, DrawingDto? Drawing, bool? IsCorrect);

public record RoomStateDto(
    string Code,
    GamePhase Phase,
    int Round,
    DateTimeOffset? PhaseEndsAt,
    DateTimeOffset ServerNow, // lets clients correct for clock skew when showing countdowns
    IReadOnlyList<PlayerDto> Players,
    int AiCount, // how many AIs this game has (public, like an impostor count); 0 in the Lobby
    int AisRemaining, // AIs not yet ejected
    bool HasTraitor, // whether one human is secretly on the AIs' side (public, like AiCount); false in the Lobby
    ActivityKind? Kind, // current round's activity; null in the Lobby
    string? Prompt, // current round's prompt; null in the Lobby
    string? QuizAnswer, // Quiz rounds only, once the Gallery opens
    IReadOnlyList<EntryDto> Entries, // empty until the Gallery opens
    RevealDto? Reveal, // the last vote's outcome; set in Reveal and GameOver
    GameOverDto? GameOver); // set only in GameOver

public record VoteCountDto(string Id, int Votes);

/// <summary>Outcome of a round's vote. EjectedPlayerId is null when nobody was ejected (tie or skips won).</summary>
/// <param name="SuspectVotes">Votes per player id, most first.</param>
/// <param name="BestEntryVotes">Votes per entry id, most first.</param>
public record RevealDto(
    string? EjectedPlayerId,
    bool EjectedWasAi,
    IReadOnlyList<VoteCountDto> SuspectVotes,
    int Skips,
    IReadOnlyList<VoteCountDto> BestEntryVotes);

/// <summary>Real names, the AIs' and the traitor's identity. Only ever sent once the game has ended.</summary>
public record UnmaskedPlayerDto(string Id, string Color, string RealName, bool IsAi, bool IsTraitor, int Score);

/// <param name="Players">Sorted by score, highest first.</param>
/// <param name="AisCaught">How many AIs were ejected. The crew wins when this equals AiCount.</param>
public record GameOverDto(int AisCaught, int AiCount, IReadOnlyList<UnmaskedPlayerDto> Players);

public record ScoreLineDto(string Reason, int Points);

/// <summary>Sent privately to each player at Reveal. Scores stay hidden from others until Game Over.</summary>
public record MyScoreDto(int Total, IReadOnlyList<ScoreLineDto> ThisRound);

/// <param name="Color">Null for Lobby messages, which are anonymous.</param>
public record ChatMessageDto(string PlayerId, string? Color, string Text, DateTimeOffset SentAt);

/// <summary>Sent privately to each human when the game starts (the Briefing).</summary>
/// <param name="AiColors">The AIs' colors. Only filled in for the traitor; empty for the crew.</param>
/// <param name="RoundPlan">The activity of each round, in order.</param>
public record MyRoleDto(PlayerRole Role, IReadOnlyList<string> AiColors, IReadOnlyList<ActivityKind> RoundPlan);

public record JoinResultDto(string RoomCode, string PlayerId);

/// <summary>Server-to-client events. Method names here are the event names the client listens for.</summary>
public interface IGameClient
{
    Task RoomUpdated(RoomStateDto state);
    Task ChatMessage(ChatMessageDto message);
    /// <summary>A player is typing in chat. Clients show an indicator for a few seconds after each event.</summary>
    Task PlayerTyping(string playerId);
    /// <summary>Your own points for the round just voted on, sent only to you at Reveal.</summary>
    Task ScoreUpdated(MyScoreDto score);
    /// <summary>Your secret role, sent only to you when the game starts.</summary>
    Task RoleAssigned(MyRoleDto role);
}
