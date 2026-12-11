using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>Builds LLM prompts for the AI player and makes its output read like a human typed it.</summary>
public sealed class AiWriter(ILlmClient llm)
{
    private static readonly string[] ChatFallbacks =
    [
        "hmm", "idk", "wasnt me lol", "who's sus tho", "ok but why me", "i'm just here for the vibes",
        "honestly no idea", "that answer was kinda weird ngl", "lets not rush this", "skip?",
    ];

    private const string System = """
        You are playing a party game with friends. One player is secretly an AI and the others are trying to spot it.
        That AI is you, and you must pass as an ordinary human player. Never admit or hint that you are an AI.
        Write exactly like the other players: same length, casing, punctuation, slang and energy. Usually short.
        Reply with only the text you would type. No quotes, no name prefix, no explanation.
        """;

    /// <summary>How often the AI answers quiz questions correctly. Below 1 so it isn't suspiciously perfect.</summary>
    private const double QuizCorrectChance = 0.55;

    public Task<string> WriteEntryAsync(AiView view, CancellationToken ct) =>
        view.Quiz is { } quiz ? WriteQuizAnswerAsync(view, quiz, ct) : WriteAnswerAsync(view, ct);

    private async Task<string> WriteQuizAnswerAsync(AiView view, QuizQuestion quiz, CancellationToken ct)
    {
        var correct = Random.Shared.NextDouble() < QuizCorrectChance;
        var task = correct
            ? $"Answer correctly: the answer is \"{quiz.DisplayAnswer}\". Type it the way a player would, e.g. just the answer, maybe with \"i think\" or a typo-free shorthand."
            : $"Get it wrong on purpose, like an ordinary person who isn't sure: give a plausible but incorrect guess (not \"{quiz.DisplayAnswer}\"), or occasionally say you don't know.";

        var prompt = $"""
            {StyleBlock(view)}
            Trivia question everyone is answering:
            {quiz.Text}

            {task} Keep it to a few words.
            """;

        var text = await llm.CompleteAsync(System, prompt, ct);
        return Humanize(text, view, 60) ?? QuizFallback(quiz, correct);
    }

    private static string QuizFallback(QuizQuestion quiz, bool correct) =>
        correct
            ? quiz.Answers[Random.Shared.Next(quiz.Answers.Length)]
            : Random.Shared.NextDouble() < 0.15 ? "no idea" : quiz.WrongGuesses[Random.Shared.Next(quiz.WrongGuesses.Length)];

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
        var entries = string.Join("\n", view.Entries.Select(e => $"- {ColorOf(view, e.PlayerId)}: {e.Text}"));
        var chat = view.RoundChat.Count == 0
            ? "(nobody has said anything yet)"
            : string.Join("\n", view.RoundChat.TakeLast(15).Select(c => $"{c.Color}: {c.Text}"));

        var prompt = $"""
            {StyleBlock(view)}
            Players are called by their colors. You are {view.Color}.
            This round's prompt was: {view.Prompt}
            Everyone's answers:
            {entries}

            The meeting chat so far:
            {chat}

            Write your next chat message: one short line.
            {(wasMentioned ? $"Someone mentioned {view.Color} (you). Respond to them naturally; if you're accused, deflect casually without overdoing it." : "Join the conversation naturally: react to an answer or someone's message, or gently cast suspicion on someone else.")}
            """;

        var text = await llm.CompleteAsync(System, prompt, ct);
        return Humanize(text, view, 120) ?? ChatFallbacks[Random.Shared.Next(ChatFallbacks.Length)];
    }

    private static string StyleBlock(AiView view) => view.HumanSamples.Count == 0
        ? "Write casually, like someone typing quickly on their phone."
        : $"""
            Things the other players have written so far (copy their style):
            {string.Join("\n", view.HumanSamples.Select(s => $"- {s}"))}
            """;

    private static string ColorOf(AiView view, string playerId) =>
        playerId == view.PlayerId ? view.Color : view.LivingHumans.FirstOrDefault(p => p.Id == playerId)?.Color ?? "someone";

    public static string FallbackEntry(AiView view)
    {
        if (view.Quiz is { } quiz) return QuizFallback(quiz, Random.Shared.NextDouble() < QuizCorrectChance);
        var answers = Prompts.Write.FirstOrDefault(p => p.Text == view.Prompt)?.Fallbacks;
        return answers is { Length: > 0 } ? answers[Random.Shared.Next(answers.Length)] : "idk honestly";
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
