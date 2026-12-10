namespace AImongUs.Server.Game;

/// <summary>A player tried something the rules don't allow. The message is safe to show to the player.</summary>
public sealed class GameRuleException(string message) : Exception(message);
