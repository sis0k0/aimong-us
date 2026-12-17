using AImongUs.Server.Contracts;

namespace AImongUs.Server.Game;

/// <summary>A read-only snapshot of a room from the AI player's point of view.</summary>
public sealed record AiView(
    GamePhase Phase,
    int Round,
    DateTimeOffset PhaseStartedAt,
    DateTimeOffset? PhaseEndsAt,
    string ConnectionId,
    string PlayerId,
    string Color,
    bool IsGhost,
    /// <summary>AIs still in play, including this one. Each talks less when there are two.</summary>
    int AisRemaining,
    ActivityKind? Kind,
    string? Prompt,
    /// <summary>Quiz rounds only. The AI knows the answer; it decides whether to get it right.</summary>
    QuizQuestion? Quiz,
    bool HasSubmitted,
    bool AllHumansSubmitted,
    bool HasVoted,
    bool AllHumansVoted,
    bool IsReady,
    bool AllHumansReady,
    /// <summary>The human secretly on the AIs' side, if any. AIs know who it is.</summary>
    string? TraitorId,
    string? TraitorColor,
    IReadOnlyList<AiViewPlayer> LivingHumans,
    IReadOnlyList<AiViewEntry> Entries,
    /// <summary>Recent things humans wrote (entries and chat), for style mimicry.</summary>
    IReadOnlyList<string> HumanSamples,
    /// <summary>Total chat messages so far in the game; grows by one per message.</summary>
    int ChatCount,
    /// <summary>This round's chat (the Meeting).</summary>
    IReadOnlyList<AiViewChat> RoundChat);

public sealed record AiViewPlayer(string Id, string Color);

/// <param name="Text">The answer, or "(a drawing)" for drawings.</param>
public sealed record AiViewEntry(string Id, string PlayerId, string Color, string Text);

public sealed record AiViewChat(string PlayerId, string Color, bool IsAi, string Text);

/// <summary>A chat message kept for the AI's context. Round 0 is the Lobby.</summary>
public sealed record ChatRecord(string PlayerId, string Color, bool IsAi, string Text, int Round, DateTimeOffset SentAt);
