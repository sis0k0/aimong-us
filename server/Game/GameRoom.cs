using AImongUs.Server.Contracts;

namespace AImongUs.Server.Game;

public sealed class GameRoom(string code)
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 10;

    private static readonly string[] Colors =
        ["Red", "Blue", "Green", "Pink", "Orange", "Yellow", "Cyan", "Lime", "Purple", "White"];

    private readonly Lock _gate = new();
    private readonly List<Player> _players = [];

    public string Code { get; } = code;
    public GamePhase Phase { get; private set; } = GamePhase.Lobby;
    public int Round { get; private set; }
    public DateTimeOffset? PhaseEndsAt { get; private set; }

    public bool IsEmpty
    {
        get { lock (_gate) return _players.Count == 0; }
    }

    public Player AddPlayer(string connectionId, string realName)
    {
        lock (_gate)
        {
            if (Phase != GamePhase.Lobby) throw new GameRuleException("That game has already started.");
            if (_players.Count >= MaxPlayers) throw new GameRuleException("That room is full.");

            var freeColors = Colors.Except(_players.Select(p => p.Color)).ToArray();
            var player = new Player
            {
                Id = Guid.NewGuid().ToString("N")[..8],
                ConnectionId = connectionId,
                RealName = realName,
                Color = freeColors[Random.Shared.Next(freeColors.Length)],
                IsHost = _players.Count == 0,
            };
            _players.Add(player);
            return player;
        }
    }

    public void RemoveByConnection(string connectionId)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId);
            if (player is null) return;

            _players.Remove(player);
            if (player.IsHost && _players.FirstOrDefault(p => !p.IsAi) is { } nextHost)
            {
                nextHost.IsHost = true;
            }
        }
    }

    public Player? FindByConnection(string connectionId)
    {
        lock (_gate) return _players.FirstOrDefault(p => p.ConnectionId == connectionId);
    }

    public void Start(string requesterConnectionId)
    {
        lock (_gate)
        {
            var requester = _players.FirstOrDefault(p => p.ConnectionId == requesterConnectionId);
            if (requester is not { IsHost: true }) throw new GameRuleException("Only the host can start the game.");
            if (Phase != GamePhase.Lobby) throw new GameRuleException("The game has already started.");
            if (_players.Count < MinPlayers) throw new GameRuleException($"You need at least {MinPlayers} players to start.");

            // TODO: add the AI player and drive phases with timers (see CLAUDE.md, next steps).
            Phase = GamePhase.Activity;
            Round = 1;
        }
    }

    public RoomStateDto ToDto()
    {
        lock (_gate)
        {
            return new RoomStateDto(
                Code,
                Phase,
                Round,
                PhaseEndsAt,
                _players.Select(p => new PlayerDto(p.Id, p.Color, p.IsHost, p.IsGhost)).ToList());
        }
    }
}
