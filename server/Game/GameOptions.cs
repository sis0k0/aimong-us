namespace AImongUs.Server.Game;

/// <summary>Timing and round settings, bound from the "Game" section of appsettings.</summary>
public sealed class GameOptions
{
    public const string Section = "Game";

    public int MaxRounds { get; set; } = 3;
    /// <summary>With this many humans or more, the game gets a second AI.</summary>
    public int SecondAiFromHumans { get; set; } = 3;
    /// <summary>With this many humans or more, one of them is secretly a traitor on the AIs' side.</summary>
    public int TraitorFromHumans { get; set; } = 4;
    /// <summary>Upper limit for the Briefing; it ends early once everyone presses Ready.</summary>
    public int BriefingSeconds { get; set; } = 25;
    public int ActivitySeconds { get; set; } = 75;
    /// <summary>Activity length in Draw rounds, which need more time than typing an answer.</summary>
    public int DrawSeconds { get; set; } = 105;
    public int GallerySeconds { get; set; } = 15;
    public int MeetingSeconds { get; set; } = 50;
    public int VoteSeconds { get; set; } = 30;
    public int RevealSeconds { get; set; } = 8;
}
