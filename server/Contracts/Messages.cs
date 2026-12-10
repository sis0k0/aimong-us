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

/// <summary>What other players can see about a player. Never includes real names or roles.</summary>
/// <param name="HasSubmitted">True once the player has answered during the current Activity.</param>
public record PlayerDto(string Id, string Color, bool IsHost, bool IsGhost, bool HasSubmitted);

/// <summary>An answer shown in the Gallery. Identified by color through PlayerId.</summary>
public record EntryDto(string Id, string PlayerId, string Text);

public record RoomStateDto(
    string Code,
    GamePhase Phase,
    int Round,
    DateTimeOffset? PhaseEndsAt,
    DateTimeOffset ServerNow, // lets clients correct for clock skew when showing countdowns
    IReadOnlyList<PlayerDto> Players,
    string? Prompt, // current round's prompt; null in the Lobby
    IReadOnlyList<EntryDto> Entries); // empty until the Gallery opens

public record ChatMessageDto(string PlayerId, string Color, string Text, DateTimeOffset SentAt);

public record JoinResultDto(string RoomCode, string PlayerId);

/// <summary>Server-to-client events. Method names here are the event names the client listens for.</summary>
public interface IGameClient
{
    Task RoomUpdated(RoomStateDto state);
    Task ChatMessage(ChatMessageDto message);
}
