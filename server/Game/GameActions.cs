using AImongUs.Server.Contracts;
using AImongUs.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace AImongUs.Server.Game;

/// <summary>
/// Player actions plus their broadcasts. Both the hub (humans) and the AI player go through here,
/// so the AI's actions look exactly like a human's to clients.
/// </summary>
public sealed class GameActions(IHubContext<GameHub, IGameClient> hub, TimeProvider clock)
{
    public const int MaxChatLength = 300;
    public const int MaxEntryLength = 200;

    public async Task SubmitEntry(GameRoom room, string connectionId, string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) throw new GameRuleException("Write something first.");
        if (text.Length > MaxEntryLength) text = text[..MaxEntryLength];

        var now = clock.GetUtcNow();
        room.SubmitEntry(connectionId, text, now);
        await hub.Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    public async Task CastVote(GameRoom room, string connectionId, string? suspectId, string? bestEntryId)
    {
        var now = clock.GetUtcNow();
        room.CastVote(connectionId, suspectId, bestEntryId, now);
        await hub.Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    public async Task SendChat(GameRoom room, string connectionId, string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return;
        if (text.Length > MaxChatLength) text = text[..MaxChatLength];

        var message = room.AddChat(connectionId, text, clock.GetUtcNow());
        await hub.Clients.Group(room.Code).ChatMessage(message);
    }

    /// <summary>Tells everyone else that this player is typing. Silently ignored when chat is closed.</summary>
    public async Task Typing(GameRoom room, string connectionId)
    {
        if (room.TypingPlayer(connectionId) is { } player)
            await hub.Clients.GroupExcept(room.Code, connectionId).PlayerTyping(player.Id);
    }
}
