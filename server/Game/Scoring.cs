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
    public const int TraitorPerHumanEjected = 100;

    /// <summary>Works out who earns what for one round. Call after ejection has been decided.</summary>
    public static Dictionary<string, List<ScoreLine>> ScoreRound(
        Round round,
        IReadOnlyList<Player> players,
        IReadOnlyList<ChatRecord> roundChat,
        Player? ejected)
    {
        var points = players.ToDictionary(p => p.Id, _ => new List<ScoreLine>());
        var allAis = players.Where(p => p.IsAi).ToList();
        var anAi = allAis.Count == 1 ? "the AI" : "an AI";
        // AIs still in play this round (ghosts are AIs ejected in earlier rounds). Call before marking this round's ejection.
        var ais = allAis.Where(p => !p.IsGhost).ToList();
        var aiIds = allAis.Select(p => p.Id).ToHashSet();
        // The traitor is on the AIs' team: their votes and chat don't earn crew points or count as "fooled".
        var traitor = players.FirstOrDefault(p => p.IsTraitor);

        var humanSuspectVotes = round.Votes
            .Where(v => v.Value.SuspectId is not null && !aiIds.Contains(v.Key) && v.Key != traitor?.Id)
            .ToList();

        foreach (var (voterId, _) in humanSuspectVotes.Where(v => aiIds.Contains(v.Value.SuspectId!)))
            points[voterId].Add(new ScoreLine($"Voted for {anAi}", VotedForAi));

        var fooled = humanSuspectVotes.Count(v => !aiIds.Contains(v.Value.SuspectId!));
        foreach (var ai in ais)
        {
            if (fooled > 0)
                points[ai.Id].Add(new ScoreLine($"Fooled {fooled} {(fooled == 1 ? "human" : "humans")}", fooled * AiPerHumanFooled));
            if (ejected != ai)
                points[ai.Id].Add(new ScoreLine("Survived the round", AiSurvivedRound));

            var firstNamer = roundChat.FirstOrDefault(c => !c.IsAi && c.PlayerId != traitor?.Id && Mentions(c.Text, ai.Color));
            if (firstNamer is not null && points.TryGetValue(firstNamer.PlayerId, out var namerPoints))
                namerPoints.Add(new ScoreLine($"First to name {anAi} in chat", FirstToNameAi));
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

        if (ejected is { IsAi: false, IsTraitor: false })
        {
            points[ejected.Id].Add(new ScoreLine("Wrongly ejected", WronglyEjected));
            if (traitor is not null)
                points[traitor.Id].Add(new ScoreLine("Got a human ejected", TraitorPerHumanEjected));
        }

        return points;
    }

    /// <summary>True if the text names the color as a whole word, ignoring case.</summary>
    public static bool Mentions(string text, string color) =>
        Regex.IsMatch(text, $@"\b{Regex.Escape(color)}\b", RegexOptions.IgnoreCase);
}

public sealed record ScoreLine(string Reason, int Points);
