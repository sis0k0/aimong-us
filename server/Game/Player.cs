namespace AImongUs.Server.Game;

public sealed class Player
{
    public required string Id { get; init; }
    public required string ConnectionId { get; init; }
    public required string RealName { get; init; }
    public required string Color { get; init; }
    public bool IsAi { get; init; }
    public bool IsHost { get; set; }
    public bool IsGhost { get; set; }
    public int Score { get; set; }
}
