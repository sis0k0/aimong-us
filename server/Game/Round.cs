namespace AImongUs.Server.Game;

/// <summary>One round's prompt and entries. Kept for the whole game so the AI can study earlier answers.</summary>
public sealed class Round(int number, string prompt)
{
    public int Number { get; } = number;
    public string Prompt { get; } = prompt;

    /// <summary>Entries keyed by player id. Order is shuffled when the Gallery opens.</summary>
    public Dictionary<string, Entry> Entries { get; } = [];
    public List<Entry> GalleryOrder { get; set; } = [];
}

public sealed class Entry
{
    public required string Id { get; init; }
    public required string PlayerId { get; init; }
    public required string Text { get; set; }
}
