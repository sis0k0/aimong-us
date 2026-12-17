using AImongUs.Server.Contracts;

namespace AImongUs.Server.Game;

public sealed class GameRoom(string code, GameOptions options)
{
    public const int MinPlayers = 2;
    /// <summary>Includes the AIs, so at most MaxPlayers - MaxAis humans can join.</summary>
    public const int MaxPlayers = 10;
    public const int MaxAis = 2;

    // Shown as the AI's "real name" at Game Over, like a human's.
    private static readonly string[] AiNames =
        ["Sam", "Alex", "Jordan", "Riley", "Casey", "Morgan", "Jamie", "Taylor", "Robin", "Charlie"];

    private static readonly string[] Colors =
        ["Red", "Blue", "Green", "Pink", "Orange", "Yellow", "Cyan", "Lime", "Purple", "White"];

    private readonly Lock _gate = new();
    private readonly List<Player> _players = [];
    private readonly List<Round> _rounds = [];
    private readonly List<ChatRecord> _chat = [];
    /// <summary>Player ids who pressed Ready in the Briefing.</summary>
    private readonly HashSet<string> _ready = [];

    public string Code { get; } = code;
    public GamePhase Phase { get; private set; } = GamePhase.Lobby;
    public int Round { get; private set; }
    public DateTimeOffset? PhaseEndsAt { get; private set; }
    public DateTimeOffset PhaseStartedAt { get; private set; }

    /// <summary>True once every AI has been ejected: the crew has won.</summary>
    private bool AllAisEjected => _players.Where(p => p.IsAi).All(p => p.IsGhost);

    /// <summary>Players who still have to act each phase. Ejected AIs drop out entirely.</summary>
    private IEnumerable<Player> ActivePlayers => _players.Where(p => !(p.IsAi && p.IsGhost));

    private Round? CurrentRound => _rounds.Count > 0 ? _rounds[^1] : null;

    /// <summary>True when no humans are left (the AI alone doesn't keep a room alive).</summary>
    public bool IsEmpty
    {
        get { lock (_gate) return _players.All(p => p.IsAi); }
    }

    public Player AddPlayer(string connectionId, string realName)
    {
        lock (_gate)
        {
            if (Phase != GamePhase.Lobby) throw new GameRuleException("That game has already started.");
            if (_players.Count >= MaxPlayers - MaxAis) throw new GameRuleException("That room is full.");

            var player = new Player
            {
                Id = Guid.NewGuid().ToString("N")[..8],
                ConnectionId = connectionId,
                RealName = realName,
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

    private bool ChatOpen => Phase is GamePhase.Lobby or GamePhase.Meeting;

    /// <summary>Records a chat message if chat is open right now (Lobby and Meeting only).</summary>
    public ChatMessageDto AddChat(string connectionId, string text, DateTimeOffset now)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (!ChatOpen) throw new GameRuleException("Chat opens during the meeting.");

            _chat.Add(new ChatRecord(player.Id, player.Color, player.IsAi, text, Round, now));
            // Lobby chat is anonymous: colors aren't dealt yet, and only humans are in the Lobby.
            return new ChatMessageDto(player.Id, Phase == GamePhase.Lobby ? null : player.Color, text, now);
        }
    }

    /// <summary>The player, if they may show a typing indicator right now; otherwise null.</summary>
    public Player? TypingPlayer(string connectionId)
    {
        lock (_gate)
        {
            return ChatOpen ? _players.FirstOrDefault(p => p.ConnectionId == connectionId) : null;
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

            var humans = _players.Count;
            if (humans >= options.TraitorFromHumans) _players[Random.Shared.Next(humans)].IsTraitor = true;
            var aiCount = humans >= options.SecondAiFromHumans ? 2 : 1;
            for (var i = 0; i < aiCount; i++) AddAiPlayer();
            // Deal colors to everyone at once, so nothing seen in the Lobby says who's human.
            var colors = Colors.OrderBy(_ => Random.Shared.Next()).ToArray();
            for (var i = 0; i < _players.Count; i++) _players[i].Color = colors[i];
            EnterPhase(GamePhase.Briefing, now);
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
                case GamePhase.Briefing: StartRound(now); break;
                case GamePhase.Activity:
                    CommitDrawingDrafts(CurrentRound!);
                    CurrentRound!.GalleryOrder = CurrentRound.Entries.Values.OrderBy(_ => Random.Shared.Next()).ToList();
                    EnterPhase(GamePhase.Gallery, now);
                    break;
                case GamePhase.Gallery: EnterPhase(GamePhase.Meeting, now); break;
                case GamePhase.Meeting: EnterPhase(GamePhase.Vote, now); break;
                case GamePhase.Vote:
                    CurrentRound!.Result = TallyVotes(CurrentRound);
                    EnterPhase(GamePhase.Reveal, now);
                    break;
                case GamePhase.Reveal when !AllAisEjected && Round < options.MaxRounds:
                    StartRound(now);
                    break;
                default: EnterPhase(GamePhase.GameOver, now); break;
            }
            return true;
        }
    }

    /// <summary>The player has read their briefing. Ends the Briefing early once everyone is ready.</summary>
    public void MarkReady(string connectionId, DateTimeOffset now)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (Phase != GamePhase.Briefing) return; // a late click after the Briefing ended

            _ready.Add(player.Id);
            if (ActivePlayers.All(p => _ready.Contains(p.Id))) PhaseEndsAt = now;
        }
    }

    /// <summary>Each human's secret role, to send privately when the Briefing starts.</summary>
    public IReadOnlyList<(string ConnectionId, MyRoleDto Role)> PrivateRoles()
    {
        lock (_gate)
        {
            var aiColors = _players.Where(p => p.IsAi).Select(p => p.Color).ToList();
            var plan = Enumerable.Range(0, options.MaxRounds).Select(i => RoundOrder[i % RoundOrder.Length]).ToList();
            return _players
                .Where(p => !p.IsAi)
                .Select(p => (p.ConnectionId, p.IsTraitor
                    ? new MyRoleDto(PlayerRole.Traitor, aiColors, plan)
                    : new MyRoleDto(PlayerRole.Crew, [], plan)))
                .ToList();
        }
    }

    /// <summary>Saves or replaces the player's text answer (Write and Quiz rounds).</summary>
    public void SubmitEntry(string connectionId, string text, DateTimeOffset now) =>
        Upsert(connectionId, now, wantDrawing: false, (round, entry) =>
        {
            entry.Text = text;
            entry.IsCorrect = round.Quiz is { } quiz ? Quiz.IsCorrect(quiz, text) : null;
        });

    /// <summary>Saves or replaces the player's drawing (Draw rounds). The drawing must already be validated.</summary>
    public void SubmitDrawing(string connectionId, DrawingDto drawing, DateTimeOffset now) =>
        Upsert(connectionId, now, wantDrawing: true, (round, entry) =>
        {
            entry.Drawing = drawing;
            round.DrawingDrafts.Remove(entry.PlayerId);
        });

    /// <summary>
    /// Autosaves what's on the player's canvas without submitting it, so it doesn't count toward
    /// ending the Activity early. Ignored outside a Draw round's Activity (e.g. a save that arrives
    /// just after time ran out). The drawing must already be validated.
    /// </summary>
    public void SaveDrawingDraft(string connectionId, DrawingDto drawing)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId);
            if (player is null || Phase != GamePhase.Activity || CurrentRound is not { Kind: ActivityKind.Draw } round) return;

            if (drawing.Strokes.Count == 0) round.DrawingDrafts.Remove(player.Id);
            else round.DrawingDrafts[player.Id] = drawing;
        }
    }

    // Called under _gate when the Activity ends. A draft is newer than any submitted drawing
    // (submitting clears it), so the player's latest canvas wins. An empty canvas never replaces
    // a submitted drawing.
    private void CommitDrawingDrafts(Round round)
    {
        foreach (var (playerId, drawing) in round.DrawingDrafts)
        {
            if (_players.All(p => p.Id != playerId)) continue;
            if (!round.Entries.TryGetValue(playerId, out var entry))
            {
                entry = new Entry { Id = Guid.NewGuid().ToString("N")[..8], PlayerId = playerId, Text = "" };
                round.Entries[playerId] = entry;
            }
            entry.Drawing = drawing;
        }
        round.DrawingDrafts.Clear();
    }

    // Ends the Activity early once everyone has submitted.
    private void Upsert(string connectionId, DateTimeOffset now, bool wantDrawing, Action<Round, Entry> apply)
    {
        lock (_gate)
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (Phase != GamePhase.Activity) throw new GameRuleException("Answers can only be sent during the activity.");

            var round = CurrentRound!;
            if (wantDrawing != (round.Kind == ActivityKind.Draw))
                throw new GameRuleException(wantDrawing ? "This round isn't a drawing round." : "This round is a drawing round.");

            if (!round.Entries.TryGetValue(player.Id, out var entry))
            {
                entry = new Entry { Id = Guid.NewGuid().ToString("N")[..8], PlayerId = player.Id, Text = "" };
                round.Entries[player.Id] = entry;
            }
            apply(round, entry);

            // The ticker moves everyone on to the Gallery on its next tick.
            if (ActivePlayers.All(p => round.Entries.ContainsKey(p.Id))) PhaseEndsAt = now;
        }
    }

    /// <summary>
    /// Saves or replaces the player's ballot. Living players vote for a suspect (null skips);
    /// ghosts only vote for the best entry. Ends the phase early once everyone has voted.
    /// </summary>
    public void CastVote(string connectionId, string? suspectId, string? bestEntryId, DateTimeOffset now)
    {
        lock (_gate)
        {
            var voter = _players.FirstOrDefault(p => p.ConnectionId == connectionId)
                ?? throw new GameRuleException("You're not in this room.");
            if (Phase != GamePhase.Vote) throw new GameRuleException("Voting hasn't started.");

            if (suspectId is not null)
            {
                if (voter.IsGhost) throw new GameRuleException("Ghosts can only vote for the best entry.");
                if (suspectId == voter.Id) throw new GameRuleException("You can't vote for yourself.");
                var suspect = _players.FirstOrDefault(p => p.Id == suspectId)
                    ?? throw new GameRuleException("That player isn't in the game.");
                if (suspect.IsGhost) throw new GameRuleException("That player has already been ejected.");
            }

            var round = CurrentRound!;
            if (bestEntryId is not null)
            {
                var entry = round.Entries.Values.FirstOrDefault(e => e.Id == bestEntryId)
                    ?? throw new GameRuleException("That entry doesn't exist.");
                if (entry.PlayerId == voter.Id) throw new GameRuleException("You can't vote for your own entry.");
            }

            round.Votes[voter.Id] = new Ballot(suspectId, bestEntryId);

            // The ticker moves everyone on to the Reveal on its next tick.
            if (ActivePlayers.All(p => round.Votes.ContainsKey(p.Id))) PhaseEndsAt = now;
        }
    }

    // Callers must hold _gate. A tie for most votes, or skips matching the top count, ejects nobody.
    private RevealResult TallyVotes(Round round)
    {
        var living = _players.Where(p => !p.IsGhost).Select(p => p.Id).ToHashSet();
        var suspectBallots = round.Votes
            .Where(v => living.Contains(v.Key))
            .Select(v => v.Value.SuspectId)
            .ToList();

        var suspectVotes = suspectBallots
            .OfType<string>()
            .Where(living.Contains)
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());
        var skips = suspectBallots.Count(id => id is null);

        var bestEntryVotes = round.Votes.Values
            .Select(v => v.BestEntryId)
            .OfType<string>()
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        Player? ejected = null;
        if (suspectVotes.Count > 0)
        {
            var top = suspectVotes.Values.Max();
            var leaders = suspectVotes.Where(kv => kv.Value == top).ToList();
            if (leaders.Count == 1 && top > skips) ejected = _players.First(p => p.Id == leaders[0].Key);
        }

        // Score before marking the ejected player, so AIs ejected this round still count as having played it.
        var points = Scoring.ScoreRound(round, _players, _chat.Where(c => c.Round == round.Number).ToList(), ejected);
        if (ejected is not null) ejected.IsGhost = true;
        foreach (var player in _players) player.Score += points[player.Id].Sum(l => l.Points);

        return new RevealResult(ejected?.Id, ejected?.IsAi ?? false, suspectVotes, skips, bestEntryVotes, points);
    }

    // Callers must hold _gate. The AI uses a fake connection id and acts through the same methods as humans.
    private void AddAiPlayer()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var takenNames = _players.Select(p => p.RealName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = AiNames.Where(n => !takenNames.Contains(n)).DefaultIfEmpty("Sam").ToArray();

        // Insert at a random position so the AI isn't always last in the crew list.
        _players.Insert(Random.Shared.Next(_players.Count + 1), new Player
        {
            Id = id,
            ConnectionId = $"ai:{id}",
            RealName = names[Random.Shared.Next(names.Length)],
            IsAi = true,
        });
    }

    /// <summary>Everything the AI may know right now: what a client can see, plus its own identity.</summary>
    /// <summary>One view per AI still in play (ejected AIs go quiet).</summary>
    public IReadOnlyList<AiView> GetAiViews()
    {
        lock (_gate)
        {
            return _players.Where(p => p.IsAi && !p.IsGhost).Select(GetAiView).ToList();
        }
    }

    // Callers must hold _gate.
    private AiView GetAiView(Player ai)
    {
        var round = CurrentRound;
        var humans = _players.Where(p => !p.IsAi).ToList();
        var samples = _rounds
            .SelectMany(r => r.Entries.Values)
            .Where(e => humans.Any(h => h.Id == e.PlayerId))
            .Select(e => e.Text)
            .Where(t => t.Length > 0) // drawings have no text
            .Concat(_chat.Where(c => !c.IsAi).Select(c => c.Text))
            .TakeLast(20)
            .ToList();

        var traitor = _players.FirstOrDefault(p => p.IsTraitor);
        return new AiView(
            Phase,
            Round,
            PhaseStartedAt,
            PhaseEndsAt,
            ai.ConnectionId,
            ai.Id,
            ai.Color,
            ai.IsGhost,
            _players.Count(p => p.IsAi && !p.IsGhost),
            round?.Kind,
            round?.Prompt,
            round?.Quiz,
            round is not null && round.Entries.ContainsKey(ai.Id),
            round is not null && humans.All(h => round.Entries.ContainsKey(h.Id)),
            round is not null && round.Votes.ContainsKey(ai.Id),
            round is not null && humans.All(h => round.Votes.ContainsKey(h.Id)),
            _ready.Contains(ai.Id),
            humans.All(h => _ready.Contains(h.Id)),
            traitor?.Id,
            traitor?.Color,
            _players.Where(p => !p.IsAi && !p.IsGhost).Select(p => new AiViewPlayer(p.Id, p.Color)).ToList(),
            EntriesVisible && round is not null
                ? round.GalleryOrder.Select(e => new AiViewEntry(e.Id, e.PlayerId, _players.FirstOrDefault(p => p.Id == e.PlayerId)?.Color ?? "someone", e.Drawing is null ? e.Text : "(a drawing)")).ToList()
                : [],
            samples,
            _chat.Count,
            _chat.Where(c => c.Round == Round).Select(c => new AiViewChat(c.PlayerId, c.Color, c.IsAi, c.Text)).ToList());
    }

    // Callers must hold _gate.
    private void StartRound(DateTimeOffset now)
    {
        Round++;
        var kind = RoundOrder[(Round - 1) % RoundOrder.Length];
        var used = _rounds.Select(r => r.Prompt).ToHashSet();
        _rounds.Add(kind switch
        {
            ActivityKind.Quiz when PickUnused(Prompts.Quiz, q => q.Text, used) is var q => new Round(Round, kind, q.Text, q),
            ActivityKind.Draw => new Round(Round, kind, PickUnused(Prompts.Draw, p => p, used)),
            _ => new Round(Round, kind, PickUnused(Prompts.Write, p => p.Text, used).Text),
        });
        EnterPhase(GamePhase.Activity, now);
    }

    /// <summary>Activity types cycle in this order, starting from round 1.</summary>
    private static readonly ActivityKind[] RoundOrder = [ActivityKind.Draw, ActivityKind.Write, ActivityKind.Quiz];

    private static T PickUnused<T>(T[] pool, Func<T, string> text, HashSet<string> used)
    {
        var fresh = pool.Where(p => !used.Contains(text(p))).ToArray();
        var choices = fresh.Length > 0 ? fresh : pool;
        return choices[Random.Shared.Next(choices.Length)];
    }

    // Callers must hold _gate.
    private void EnterPhase(GamePhase phase, DateTimeOffset now)
    {
        Phase = phase;
        PhaseStartedAt = now;
        var seconds = phase switch
        {
            GamePhase.Briefing => options.BriefingSeconds,
            GamePhase.Activity => CurrentRound?.Kind == ActivityKind.Draw ? options.DrawSeconds : options.ActivitySeconds,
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
                    p.Id,
                    Phase == GamePhase.Lobby ? null : p.Color,
                    // The host is always human, so the tag would give one human away mid-game.
                    p.IsHost && Phase is GamePhase.Lobby or GamePhase.GameOver,
                    p.IsGhost,
                    HasActed(p))).ToList(),
                _players.Count(p => p.IsAi),
                _players.Count(p => p.IsAi && !p.IsGhost),
                _players.Any(p => p.IsTraitor),
                CurrentRound?.Kind,
                CurrentRound?.Prompt,
                EntriesVisible ? CurrentRound!.Quiz?.DisplayAnswer : null,
                EntriesVisible
                    ? CurrentRound!.GalleryOrder.Select(e => new EntryDto(e.Id, e.PlayerId, e.Text, e.Drawing, e.IsCorrect)).ToList()
                    : [],
                Phase is GamePhase.Reveal or GamePhase.GameOver && CurrentRound?.Result is { } result
                    ? new RevealDto(
                        result.EjectedPlayerId,
                        result.EjectedWasAi,
                        ToCounts(result.SuspectVotes),
                        result.Skips,
                        ToCounts(result.BestEntryVotes))
                    : null,
                Phase == GamePhase.GameOver
                    ? new GameOverDto(
                        _players.Count(p => p.IsAi && p.IsGhost),
                        _players.Count(p => p.IsAi),
                        _players
                            .OrderByDescending(p => p.Score)
                            .Select(p => new UnmaskedPlayerDto(p.Id, p.Color, p.RealName, p.IsAi, p.IsTraitor, p.Score))
                            .ToList())
                    : null);
        }
    }

    /// <summary>Each human's own points for the last vote plus their total, to send privately at Reveal.</summary>
    public IReadOnlyList<(string ConnectionId, MyScoreDto Score)> PrivateScores()
    {
        lock (_gate)
        {
            if (CurrentRound?.Result is not { } result) return [];
            return _players
                .Where(p => !p.IsAi)
                .Select(p => (p.ConnectionId, new MyScoreDto(
                    p.Score,
                    result.Points.TryGetValue(p.Id, out var lines)
                        ? lines.Select(l => new ScoreLineDto(l.Reason, l.Points)).ToList()
                        : [])))
                .ToList();
        }
    }

    // Callers must hold _gate.
    private bool HasActed(Player p) => Phase switch
    {
        GamePhase.Briefing => _ready.Contains(p.Id),
        GamePhase.Activity => CurrentRound!.Entries.ContainsKey(p.Id),
        GamePhase.Vote => CurrentRound!.Votes.ContainsKey(p.Id),
        _ => false,
    };

    private static List<VoteCountDto> ToCounts(IReadOnlyDictionary<string, int> votes) =>
        votes.OrderByDescending(kv => kv.Value).Select(kv => new VoteCountDto(kv.Key, kv.Value)).ToList();
}
