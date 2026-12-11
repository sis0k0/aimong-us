using AImongUs.Server.Contracts;
using AImongUs.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace AImongUs.Server.Game;

/// <summary>Advances every room whose phase timer has run out and broadcasts the new state.</summary>
public sealed class PhaseTicker(
    RoomManager rooms,
    IHubContext<GameHub, IGameClient> hub,
    TimeProvider clock,
    ILogger<PhaseTicker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = clock.GetUtcNow();
            foreach (var room in rooms.All)
            {
                try
                {
                    if (!room.Tick(now)) continue;
                    await hub.Clients.Group(room.Code).RoomUpdated(room.ToDto(now));
                    if (room.Phase == GamePhase.Reveal)
                    {
                        foreach (var (connectionId, score) in room.PrivateScores())
                            await hub.Clients.Client(connectionId).ScoreUpdated(score);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to advance room {Code}", room.Code);
                }
            }
        }
    }
}
