using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>Builds LLM prompts for the AI player and makes its output read like a human typed it.</summary>
public sealed class AiWriter(ILlmClient llm)
{
    private static readonly string[] ChatFallbacks =
    [
        "hmm", "not sure", "wasnt me", "so who do we think it is", "ok but why me", "i'm just here to draw",
        "honestly no idea", "that answer was a bit weird", "lets not rush this", "skip?",
    ];

    /// <summary>Fallback lines that frame someone. {0} is the scapegoat's color.</summary>
    private static readonly string[] FramingFallbacks =
    [
        "{0} that answer was way too polished", "honestly {0} seems like the bot", "why is {0} so quiet",
        "{0} seems suspicious to me", "{0}'s answer sounds like a chatgpt reply", "i'm voting {0}",
    ];

    private const string System = """
        You are playing a party game with friends. One player is secretly an AI and the others are trying to spot it.
        That AI is you, and you must pass as an ordinary human player. Never admit or hint that you are an AI.
        Write exactly like the other players: same length, casing, punctuation and energy. Usually short.
        Never use slang or internet abbreviations (no "ngl", "bro", "tbh", "fr", "lol", "idk", "lowkey", "bestie" and the like), even if other players do. Plain casual words only.
        Reply with only the text you would type. No quotes, no name prefix, no explanation.
        """;

    public Task<string> WriteEntryAsync(AiView view, CancellationToken ct) => WriteAnswerAsync(view, ct);

    private async Task<string> WriteAnswerAsync(AiView view, CancellationToken ct)
    {
        var prompt = $"""
            {StyleBlock(view)}
            The prompt everyone is answering this round:
            {view.Prompt}

            Write your answer. One line, at most {GameActions.MaxEntryLength} characters, and keep it about as long as the other players' answers.
            """;

        var text = await llm.CompleteAsync(System, prompt, ct);
        return Humanize(text, view, GameActions.MaxEntryLength) ?? FallbackEntry(view);
    }

    public async Task<string> WriteChatAsync(AiView view, bool wasMentioned, CancellationToken ct)
    {
        var entries = string.Join("\n", view.Entries.Select(e => $"- {e.Color}: {e.Text}"));
        var chat = view.RoundChat.Count == 0
            ? "(nobody has said anything yet)"
            : string.Join("\n", view.RoundChat.TakeLast(15).Select(c => $"{c.Color}: {c.Text}"));

        var scapegoat = PickScapegoat(view);
        var prompt = $"""
            {StyleBlock(view)}
            Players are called by their colors. You are {view.Color}.
            {(view.TraitorColor is { } ally ? $"Secret: {ally} is a human on your side. Never accuse {ally}, and don't defend them so obviously that it links you together." : "")}
            This round's prompt was: {view.Prompt}
            Everyone's answers:
            {entries}

            The meeting chat so far:
            {chat}

            Your strategy: frame the humans. Get them suspecting each other so nobody looks at you.
            {(scapegoat is null ? "" : $"This round, pin it on {scapegoat}. Point at something specific in their answer or messages that sounds robotic, too polished, too generic or just off, and agree with anyone else who suspects them. Stay casual, like a hunch, not a lawyer.")}

            Write your next chat message: one short line.
            {(wasMentioned
                ? $"Someone mentioned {view.Color} (you). If you're accused, brush it off and turn it around: redirect suspicion onto {scapegoat ?? "someone else"} with a reason. Otherwise reply naturally."
                : $"Push suspicion onto {scapegoat ?? "another player"}, or back up someone who's already accusing them. Sound like a player trying to catch the AI, not like you're defending yourself.")}
            """;

        var text = await llm.CompleteAsync(System, prompt, ct);
        return Humanize(text, view, 120) ?? (scapegoat is not null && Random.Shared.NextDouble() < 0.6
            ? string.Format(FramingFallbacks[Random.Shared.Next(FramingFallbacks.Length)], scapegoat.ToLowerInvariant())
            : ChatFallbacks[Random.Shared.Next(ChatFallbacks.Length)]);
    }

    /// <summary>
    /// The human this AI tries to frame this round. Stable within a round so its accusations stay consistent,
    /// and different per AI so two AIs don't gang up on the same player too obviously. Never the traitor.
    /// </summary>
    private static string? PickScapegoat(AiView view)
    {
        var targets = view.LivingHumans.Where(h => h.Id != view.TraitorId).OrderBy(h => h.Id).ToList();
        if (targets.Count == 0) return null;
        var seed = $"{view.PlayerId}:{view.Round}".Aggregate(17, (h, c) => unchecked(h * 31 + c));
        return targets[(seed & int.MaxValue) % targets.Count].Color;
    }

    private static string StyleBlock(AiView view) => view.HumanSamples.Count == 0
        ? "Write casually, like someone typing quickly on their phone."
        : $"""
            Things the other players have written so far (copy their style):
            {string.Join("\n", view.HumanSamples.Select(s => $"- {s}"))}
            """;


    public static string FallbackEntry(AiView view)
    {
        var answers = Prompts.Write.FirstOrDefault(p => p.Text == view.Prompt)?.Fallbacks;
        return answers is { Length: > 0 } ? answers[Random.Shared.Next(answers.Length)] : "honestly not sure";
    }

    /// <summary>Cleans the model's output and nudges it toward the humans' style. Returns null if nothing usable is left.</summary>
    internal static string? Humanize(string? text, AiView view, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        line = line.Trim().Trim('"', '“', '”', '\'', '`').Trim();

        // Drop a "Blue:" style prefix if the model added one.
        if (line.StartsWith(view.Color + ":", StringComparison.OrdinalIgnoreCase)) line = line[(view.Color.Length + 1)..].Trim();
        if (line.Length == 0) return null;
        if (line.Length > maxLength) line = line[..maxLength].TrimEnd();

        var samples = view.HumanSamples;
        if (samples.Count >= 3)
        {
            var lowercaseShare = samples.Count(s => s == s.ToLowerInvariant()) / (double)samples.Count;
            if (lowercaseShare > 0.6) line = line.ToLowerInvariant();

            var periodShare = samples.Count(s => s.TrimEnd().EndsWith('.')) / (double)samples.Count;
            if (periodShare < 0.3 && line.EndsWith('.') && !line.EndsWith("..")) line = line[..^1];
        }

        return Random.Shared.NextDouble() < 0.12 ? AddTypo(line) : line;
    }

    // Swaps two adjacent letters in one longer word.
    private static string AddTypo(string line)
    {
        var words = line.Split(' ');
        var candidates = Enumerable.Range(0, words.Length).Where(i => words[i].Length >= 5 && words[i].All(char.IsLetter)).ToArray();
        if (candidates.Length == 0) return line;

        var w = candidates[Random.Shared.Next(candidates.Length)];
        var chars = words[w].ToCharArray();
        var at = Random.Shared.Next(1, chars.Length - 2);
        (chars[at], chars[at + 1]) = (chars[at + 1], chars[at]);
        words[w] = new string(chars);
        return string.Join(' ', words);
    }
}
