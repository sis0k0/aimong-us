using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace AImongUs.Server.Game;

/// <summary>Holds all live rooms in memory and tracks which room each connection is in.</summary>
public sealed class RoomManager(IOptions<GameOptions> options)
{
    // No I or O, so codes are easy to read aloud.
    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int CodeLength = 4;

    private readonly ConcurrentDictionary<string, GameRoom> _rooms = new();
    private readonly ConcurrentDictionary<string, string> _roomByConnection = new();

    public GameRoom CreateRoom()
    {
        while (true)
        {
            var code = string.Create(CodeLength, 0, static (span, _) =>
            {
                for (var i = 0; i < span.Length; i++) span[i] = CodeChars[Random.Shared.Next(CodeChars.Length)];
            });

            var room = new GameRoom(code, options.Value);
            if (_rooms.TryAdd(code, room)) return room;
        }
    }

    public IEnumerable<GameRoom> All => _rooms.Values;

    public GameRoom? GetRoom(string code) =>
        _rooms.TryGetValue(code.Trim().ToUpperInvariant(), out var room) ? room : null;

    public bool IsInRoom(string connectionId) => _roomByConnection.ContainsKey(connectionId);

    public void Track(string connectionId, string roomCode) => _roomByConnection[connectionId] = roomCode;

    public GameRoom? RoomFor(string connectionId) =>
        _roomByConnection.TryGetValue(connectionId, out var code) ? GetRoom(code) : null;

    public GameRoom? Untrack(string connectionId) =>
        _roomByConnection.TryRemove(connectionId, out var code) ? GetRoom(code) : null;

    public void RemoveIfEmpty(GameRoom room)
    {
        if (room.IsEmpty) _rooms.TryRemove(room.Code, out _);
    }
}
