using AImongUs.Server.Contracts;

namespace AImongUs.Server.Game;

public sealed class GameRoom(string code, GameOptions options)
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 10;

    private static readonly string[] Colors =
        ["Red", "Blue", "Green", "Pink", "Orange", "Yellow", "Cyan", "Lime", "Purple", "White"];

    private readonly Lock _gate = new();
    private readonly List<Player> _players = [];
    private readonly List<Round> _rounds = [];

    public string Code { get; } = code;
    public GamePhase Phase { get; private set; } = GamePhase.Lobby;
    public int Round { get; private set; }
    public DateTimeOffset? PhaseEndsAt { get; private set; }

    private Round? CurrentRound => _rounds.Count > 0 ? _rounds[^1] : null;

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

    /// <summary>Returns the sender if chat is open right now (Lobby and Meeting only).</summary>
    public Player AuthorizeChat(string connectionId)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (Phase is not (GamePhase.Lobby or GamePhase.Meeting))
                throw new GameRuleException("Chat opens during the meeting.");
            return player;
        }
    }

    public void Start(string requesterConnectionId, DateTimeOffset now)
    {
        lock (_gate)
        {
            var requester = _players.FirstOrDefault(p => p.ConnectionId == requesterConnectionId);
            if (requester is not { IsHost: true }) throw new GameRuleException("Only the host can start the game.");
            if (Phase != GamePhase.Lobby) throw new GameRuleException("The game has already started.");
            if (_players.Count < MinPlayers) throw new GameRuleException($"You need at least {MinPlayers} players to start.");

            // TODO: add the AI player (see CLAUDE.md, next steps).
            StartRound(now);
        }
    }

    /// <summary>Moves to the next phase if the current one has timed out. Returns true if the phase changed.</summary>
    public bool Tick(DateTimeOffset now)
    {
        lock (_gate)
        {
            if (PhaseEndsAt is not { } endsAt || now < endsAt) return false;

            switch (Phase)
            {
                case GamePhase.Activity:
                    CurrentRound!.GalleryOrder = CurrentRound.Entries.Values.OrderBy(_ => Random.Shared.Next()).ToList();
                    EnterPhase(GamePhase.Gallery, now);
                    break;
                case GamePhase.Gallery: EnterPhase(GamePhase.Meeting, now); break;
                case GamePhase.Meeting: EnterPhase(GamePhase.Vote, now); break;
                case GamePhase.Vote: EnterPhase(GamePhase.Reveal, now); break;
                case GamePhase.Reveal when Round < options.MaxRounds:
                    StartRound(now);
                    break;
                default: EnterPhase(GamePhase.GameOver, now); break;
            }
            return true;
        }
    }

    /// <summary>Saves or replaces the player's answer for this round. Ends the phase early once everyone has answered.</summary>
    public void SubmitEntry(string connectionId, string text, DateTimeOffset now)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (Phase != GamePhase.Activity) throw new GameRuleException("Answers can only be sent during the activity.");

            var round = CurrentRound!;
            if (round.Entries.TryGetValue(player.Id, out var existing))
            {
                existing.Text = text;
            }
            else
            {
                round.Entries[player.Id] = new Entry { Id = Guid.NewGuid().ToString("N")[..8], PlayerId = player.Id, Text = text };
            }

            // The ticker moves everyone on to the Gallery on its next tick.
            if (_players.All(p => round.Entries.ContainsKey(p.Id))) PhaseEndsAt = now;
        }
    }

    // Callers must hold _gate.
    private void StartRound(DateTimeOffset now)
    {
        Round++;
        var used = _rounds.Select(r => r.Prompt).ToHashSet();
        var fresh = Prompts.Text.Where(p => !used.Contains(p)).ToArray();
        var pool = fresh.Length > 0 ? fresh : Prompts.Text;
        _rounds.Add(new Round(Round, pool[Random.Shared.Next(pool.Length)]));
        EnterPhase(GamePhase.Activity, now);
    }

    // Callers must hold _gate.
    private void EnterPhase(GamePhase phase, DateTimeOffset now)
    {
        Phase = phase;
        var seconds = phase switch
        {
            GamePhase.Activity => options.ActivitySeconds,
            GamePhase.Gallery => options.GallerySeconds,
            GamePhase.Meeting => options.MeetingSeconds,
            GamePhase.Vote => options.VoteSeconds,
            GamePhase.Reveal => options.RevealSeconds,
            _ => 0,
        };
        PhaseEndsAt = seconds > 0 ? now.AddSeconds(seconds) : null;
    }

    // Entries stay hidden while people are still answering, so nobody copies or spots the AI's timing.
    private bool EntriesVisible => Phase is GamePhase.Gallery or GamePhase.Meeting or GamePhase.Vote or GamePhase.Reveal;

    public RoomStateDto ToDto(DateTimeOffset now)
    {
        lock (_gate)
        {
            return new RoomStateDto(
                Code,
                Phase,
                Round,
                PhaseEndsAt,
                now,
                _players.Select(p => new PlayerDto(
                    p.Id, p.Color, p.IsHost, p.IsGhost,
                    Phase == GamePhase.Activity && CurrentRound!.Entries.ContainsKey(p.Id))).ToList(),
                CurrentRound?.Prompt,
                EntriesVisible
                    ? CurrentRound!.GalleryOrder.Select(e => new EntryDto(e.Id, e.PlayerId, e.Text)).ToList()
                    : []);
        }
    }
}
