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

    public async Task SubmitDrawing(GameRoom room, string connectionId, DrawingDto? drawing)
    {
        var clean = Sanitize(drawing);
        var now = clock.GetUtcNow();
        room.SubmitDrawing(connectionId, clean, now);
        await hub.Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    /// <summary>
    /// Autosave of an unsubmitted canvas. No broadcast: nothing visible changes, and other players
    /// mustn't learn who has started drawing.
    /// </summary>
    public void SaveDrawingDraft(GameRoom room, string connectionId, DrawingDto? drawing)
    {
        // An empty canvas (cleared or all undone) clears the draft. Sanitize rejects empty drawings.
        var empty = !(drawing?.Strokes ?? []).Any(s => s?.Points is { Count: >= 2 });
        room.SaveDrawingDraft(connectionId, empty ? new DrawingDto([]) : Sanitize(drawing));
    }

    /// <summary>Clamps coordinates and widths, maps unknown colors to the first pen color, and enforces size limits.</summary>
    public static DrawingDto Sanitize(DrawingDto? drawing)
    {
        var strokes = (drawing?.Strokes ?? [])
            .Where(s => s?.Points is { Count: >= 2 })
            .ToList();
        if (strokes.Count == 0) throw new GameRuleException("Draw something first.");
        if (strokes.Count > DrawingLimits.MaxStrokes) throw new GameRuleException("That drawing has too many strokes.");
        if (strokes.Sum(s => s.Points.Count / 2) > DrawingLimits.MaxPoints) throw new GameRuleException("That drawing is too detailed.");

        return new DrawingDto(strokes.Select(s =>
        {
            var points = new int[s.Points.Count / 2 * 2];
            for (var i = 0; i < points.Length; i += 2)
            {
                points[i] = Math.Clamp(s.Points[i], 0, DrawingLimits.Width);
                points[i + 1] = Math.Clamp(s.Points[i + 1], 0, DrawingLimits.Height);
            }
            var color = DrawingLimits.Palette.Contains(s.Color?.ToLowerInvariant()) ? s.Color!.ToLowerInvariant() : DrawingLimits.Palette[0];
            return new StrokeDto(color, Math.Clamp(s.Width, DrawingLimits.MinStrokeWidth, DrawingLimits.MaxStrokeWidth), points);
        }).ToList());
    }

    public async Task Ready(GameRoom room, string connectionId)
    {
        var now = clock.GetUtcNow();
        room.MarkReady(connectionId, now);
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
