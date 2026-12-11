namespace AImongUs.Server.Game;

/// <summary>Timing and round settings, bound from the "Game" section of appsettings.</summary>
public sealed class GameOptions
{
    public const string Section = "Game";

    public int MaxRounds { get; set; } = 3;
    /// <summary>With this many humans or more, the game gets a second AI.</summary>
    public int SecondAiFromHumans { get; set; } = 3;
    public int ActivitySeconds { get; set; } = 60;
    public int GallerySeconds { get; set; } = 15;
    public int MeetingSeconds { get; set; } = 60;
    public int VoteSeconds { get; set; } = 20;
    public int RevealSeconds { get; set; } = 8;
}
