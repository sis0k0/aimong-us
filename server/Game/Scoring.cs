using System.Text.RegularExpressions;

namespace AImongUs.Server.Game;

/// <summary>Point values and the per-round scoring rules (see "Scoring" in CLAUDE.md).</summary>
public static class Scoring
{
    public const int VotedForAi = 100;
    public const int FirstToNameAi = 50;
    public const int PerBestEntryVote = 25;
    public const int AiPerHumanFooled = 25;
    public const int AiSurvivedRound = 50;
    public const int WronglyEjected = 30;
    public const int QuizCorrect = 25;

    /// <summary>Works out who earns what for one round. Call after ejection has been decided.</summary>
    public static Dictionary<string, List<ScoreLine>> ScoreRound(
        Round round,
        IReadOnlyList<Player> players,
        IReadOnlyList<ChatRecord> roundChat,
        Player? ejected)
    {
        var points = players.ToDictionary(p => p.Id, _ => new List<ScoreLine>());
        var ai = players.FirstOrDefault(p => p.IsAi);

        if (ai is not null)
        {
            var suspectVotes = round.Votes.Where(v => v.Value.SuspectId is not null).ToList();

            foreach (var (voterId, _) in suspectVotes.Where(v => v.Value.SuspectId == ai.Id))
                points[voterId].Add(new ScoreLine("Voted for the AI", VotedForAi));

            var fooled = suspectVotes.Count(v => v.Value.SuspectId != ai.Id && v.Key != ai.Id);
            if (fooled > 0)
                points[ai.Id].Add(new ScoreLine($"Fooled {fooled} {(fooled == 1 ? "human" : "humans")}", fooled * AiPerHumanFooled));
            if (ejected != ai)
                points[ai.Id].Add(new ScoreLine("Survived the round", AiSurvivedRound));

            var firstNamer = roundChat.FirstOrDefault(c => !c.IsAi && Mentions(c.Text, ai.Color));
            if (firstNamer is not null && points.TryGetValue(firstNamer.PlayerId, out var namerPoints))
                namerPoints.Add(new ScoreLine("First to name the AI in chat", FirstToNameAi));
        }

        foreach (var group in round.Votes.Values.Select(v => v.BestEntryId).OfType<string>().GroupBy(id => id))
        {
            var author = round.Entries.Values.FirstOrDefault(e => e.Id == group.Key)?.PlayerId;
            if (author is null || !points.TryGetValue(author, out var authorPoints)) continue;
            var n = group.Count();
            authorPoints.Add(new ScoreLine($"{n} best-entry {(n == 1 ? "vote" : "votes")}", n * PerBestEntryVote));
        }

        foreach (var entry in round.Entries.Values.Where(e => e.IsCorrect == true))
        {
            if (points.TryGetValue(entry.PlayerId, out var quizPoints))
                quizPoints.Add(new ScoreLine("Correct quiz answer", QuizCorrect));
        }

        if (ejected is { IsAi: false })
            points[ejected.Id].Add(new ScoreLine("Wrongly ejected", WronglyEjected));

        return points;
    }

    /// <summary>True if the text names the color as a whole word, ignoring case.</summary>
    public static bool Mentions(string text, string color) =>
        Regex.IsMatch(text, $@"\b{Regex.Escape(color)}\b", RegexOptions.IgnoreCase);
}

public sealed record ScoreLine(string Reason, int Points);
