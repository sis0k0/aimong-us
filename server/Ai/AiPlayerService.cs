using System.Collections.Concurrent;
using AImongUs.Server.Contracts;
using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>Runs every AI player. One <see cref="AiBrain"/> per AI (a room can have two), stepped a few times a second.</summary>
public sealed class AiPlayerService(
    RoomManager rooms,
    GameActions actions,
    AiWriter writer,
    AiDoodler doodler,
    TimeProvider clock,
    ILogger<AiPlayerService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(300);
    private readonly ConcurrentDictionary<string, AiBrain> _brains = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = clock.GetUtcNow();
            var live = new HashSet<string>();

            foreach (var room in rooms.All)
            {
                try
                {
                    foreach (var view in room.GetAiViews())
                    {
                        if (view.Phase == GamePhase.GameOver) continue;
                        var key = $"{room.Code}:{view.PlayerId}";
                        live.Add(key);
                        _brains.GetOrAdd(key, _ => new AiBrain(room, actions, writer, doodler, logger, stoppingToken)).Step(view, now);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "AI step failed in room {Code}", room.Code);
                }
            }

            foreach (var key in _brains.Keys.Where(k => !live.Contains(k))) _brains.TryRemove(key, out _);
        }
    }
}
