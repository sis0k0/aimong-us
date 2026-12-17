using AImongUs.Server.Contracts;
using AImongUs.Server.Game;
using Microsoft.AspNetCore.SignalR;

namespace AImongUs.Server.Hubs;

public sealed class GameHub(RoomManager rooms, GameActions actions, TimeProvider clock) : Hub<IGameClient>
{
    private const int MaxNameLength = 20;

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
        foreach (var (connectionId, role) in room.PrivateRoles())
            await Clients.Client(connectionId).RoleAssigned(role);
    }

    /// <summary>Done reading the Briefing. Round 1 starts once everyone is ready (or time runs out).</summary>
    public Task Ready() =>
        Rules(() => actions.Ready(CurrentRoom(), Context.ConnectionId));

    public Task SubmitEntry(string text) =>
        Rules(() => actions.SubmitEntry(CurrentRoom(), Context.ConnectionId, text));

    public Task SubmitDrawing(DrawingDto drawing) =>
        Rules(() => actions.SubmitDrawing(CurrentRoom(), Context.ConnectionId, drawing));

    /// <summary>
    /// Autosaves the canvas without submitting. When the Activity's time runs out, the latest
    /// draft is entered for the player even if they never pressed Submit.
    /// </summary>
    public void SaveDrawingDraft(DrawingDto drawing) =>
        Rules(() => actions.SaveDrawingDraft(CurrentRoom(), Context.ConnectionId, drawing));

    /// <param name="suspectId">Player you think is the AI, or null to skip. Ghosts must pass null.</param>
    /// <param name="bestEntryId">Entry you liked best, or null.</param>
    public Task CastVote(string? suspectId, string? bestEntryId) =>
        Rules(() => actions.CastVote(CurrentRoom(), Context.ConnectionId, suspectId, bestEntryId));

    public Task SendChat(string text) =>
        Rules(() => actions.SendChat(CurrentRoom(), Context.ConnectionId, text));

    /// <summary>Call while the player is typing in chat (clients throttle this to every couple of seconds).</summary>
    public Task Typing() =>
        rooms.RoomFor(Context.ConnectionId) is { } room ? actions.Typing(room, Context.ConnectionId) : Task.CompletedTask;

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

    private static async Task Rules(Func<Task> action)
    {
        try { await action(); }
        catch (GameRuleException ex) { throw new HubException(ex.Message); }
    }
}
