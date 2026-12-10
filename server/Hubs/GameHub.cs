using AImongUs.Server.Contracts;
using AImongUs.Server.Game;
using Microsoft.AspNetCore.SignalR;

namespace AImongUs.Server.Hubs;

public sealed class GameHub(RoomManager rooms, TimeProvider clock) : Hub<IGameClient>
{
    private const int MaxNameLength = 20;
    private const int MaxChatLength = 300;
    private const int MaxEntryLength = 200;

    public Task<JoinResultDto> CreateRoom(string displayName) =>
        Join(rooms.CreateRoom(), displayName);

    public Task<JoinResultDto> JoinRoom(string roomCode, string displayName)
    {
        var room = rooms.GetRoom(roomCode ?? "") ?? throw new HubException("No room with that code.");
        return Join(room, displayName);
    }

    public async Task StartGame()
    {
        var room = CurrentRoom();
        var now = clock.GetUtcNow();
        Rules(() => room.Start(Context.ConnectionId, now));
        await Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    public async Task SubmitEntry(string text)
    {
        var room = CurrentRoom();

        text = (text ?? "").Trim();
        if (text.Length == 0) throw new HubException("Write something first.");
        if (text.Length > MaxEntryLength) text = text[..MaxEntryLength];

        var now = clock.GetUtcNow();
        Rules(() => room.SubmitEntry(Context.ConnectionId, text, now));
        await Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    /// <param name="suspectId">Player you think is the AI, or null to skip. Ghosts must pass null.</param>
    /// <param name="bestEntryId">Entry you liked best, or null.</param>
    public async Task CastVote(string? suspectId, string? bestEntryId)
    {
        var room = CurrentRoom();
        var now = clock.GetUtcNow();
        Rules(() => room.CastVote(Context.ConnectionId, suspectId, bestEntryId, now));
        await Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
    }

    public async Task SendChat(string text)
    {
        var room = CurrentRoom();
        var player = Rules(() => room.AuthorizeChat(Context.ConnectionId));

        text = (text ?? "").Trim();
        if (text.Length == 0) return;
        if (text.Length > MaxChatLength) text = text[..MaxChatLength];

        await Clients.Group(room.Code).ChatMessage(
            new ChatMessageDto(player.Id, player.Color, text, DateTimeOffset.UtcNow));
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // TODO: allow rejoining after a dropped connection instead of removing the player.
        if (rooms.Untrack(Context.ConnectionId) is { } room)
        {
            room.RemoveByConnection(Context.ConnectionId);
            rooms.RemoveIfEmpty(room);
            if (!room.IsEmpty) await Clients.Group(room.Code).RoomUpdated(room.ToDto(clock.GetUtcNow()));
        }

        await base.OnDisconnectedAsync(exception);
    }

    private async Task<JoinResultDto> Join(GameRoom room, string displayName)
    {
        if (rooms.IsInRoom(Context.ConnectionId)) throw new HubException("You're already in a room.");

        var name = (displayName ?? "").Trim();
        if (name.Length is 0 or > MaxNameLength)
            throw new HubException($"Enter a name between 1 and {MaxNameLength} characters.");

        var player = Rules(() => room.AddPlayer(Context.ConnectionId, name));
        rooms.Track(Context.ConnectionId, room.Code);

        await Groups.AddToGroupAsync(Context.ConnectionId, room.Code);
        await Clients.Group(room.Code).RoomUpdated(room.ToDto(clock.GetUtcNow()));

        return new JoinResultDto(room.Code, player.Id);
    }

    private GameRoom CurrentRoom() =>
        rooms.RoomFor(Context.ConnectionId) ?? throw new HubException("You're not in a room.");

    // Turns rule violations into HubExceptions, whose messages reach the client.
    private static T Rules<T>(Func<T> action)
    {
        try { return action(); }
        catch (GameRuleException ex) { throw new HubException(ex.Message); }
    }

    private static void Rules(Action action) => Rules(() => { action(); return 0; });
}
