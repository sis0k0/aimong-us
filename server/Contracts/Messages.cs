namespace AImongUs.Server.Contracts;

// Keep in sync with client/src/app/core/contracts.ts.
// Enums are serialized as strings; properties as camelCase.

public enum GamePhase
{
    Lobby,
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
    Write,
    Quiz
}

/// <summary>What other players can see about a player. Never includes real names or roles.</summary>
/// <param name="HasSubmitted">True once the player has acted in the current phase: answered in Activity, voted in Vote.</param>
public record PlayerDto(string Id, string Color, bool IsHost, bool IsGhost, bool HasSubmitted);

/// <summary>An answer shown in the Gallery. Identified by color through PlayerId.</summary>
/// <param name="IsCorrect">Quiz rounds only: whether the answer was right. Null otherwise.</param>
public record EntryDto(string Id, string PlayerId, string Text, bool? IsCorrect);

public record RoomStateDto(
    string Code,
    GamePhase Phase,
    int Round,
    DateTimeOffset? PhaseEndsAt,
    DateTimeOffset ServerNow, // lets clients correct for clock skew when showing countdowns
    IReadOnlyList<PlayerDto> Players,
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

/// <summary>Real names and the AI's identity. Only ever sent once the game has ended.</summary>
public record UnmaskedPlayerDto(string Id, string Color, string RealName, bool IsAi, int Score);

/// <param name="Players">Sorted by score, highest first.</param>
public record GameOverDto(bool AiCaught, IReadOnlyList<UnmaskedPlayerDto> Players);

public record ScoreLineDto(string Reason, int Points);

/// <summary>Sent privately to each player at Reveal. Scores stay hidden from others until Game Over.</summary>
public record MyScoreDto(int Total, IReadOnlyList<ScoreLineDto> ThisRound);

public record ChatMessageDto(string PlayerId, string Color, string Text, DateTimeOffset SentAt);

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
}
