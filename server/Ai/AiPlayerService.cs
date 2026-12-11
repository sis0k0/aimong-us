using System.Collections.Concurrent;
using AImongUs.Server.Contracts;
using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>Runs every room's AI player. One <see cref="AiBrain"/> per room, stepped a few times a second.</summary>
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
                    if (room.GetAiView() is not { } view || view.Phase == GamePhase.GameOver) continue;
                    live.Add(room.Code);
                    _brains.GetOrAdd(room.Code, _ => new AiBrain(room, actions, writer, doodler, logger, stoppingToken)).Step(view, now);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "AI step failed in room {Code}", room.Code);
                }
            }

            foreach (var code in _brains.Keys.Where(c => !live.Contains(c))) _brains.TryRemove(code, out _);
        }
    }
}
