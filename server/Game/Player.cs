namespace AImongUs.Server.Game;

public sealed class Player
{
    public required string Id { get; init; }
    public required string ConnectionId { get; init; }
    public required string RealName { get; init; }
    /// <summary>
    /// Empty in the Lobby. Every player, AIs included, gets a random color when the game starts,
    /// so colors seen before the AI joins can't mark someone as human.
    /// </summary>
    public string Color { get; set; } = "";
    public bool IsAi { get; init; }
    public bool IsHost { get; set; }
    public bool IsGhost { get; set; }
    public int Score { get; set; }
}
