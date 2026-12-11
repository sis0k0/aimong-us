using System.Text;

namespace AImongUs.Server.Game;

/// <summary>Lenient checking of free-text quiz answers.</summary>
public static class Quiz
{
    private static readonly string[] Articles = ["the ", "a ", "an "];

    /// <summary>
    /// True if the answer is an accepted answer, or contains one as whole words
    /// ("it's canberra" and "Canberra!" both match "canberra").
    /// </summary>
    public static bool IsCorrect(QuizQuestion question, string answer)
    {
        var padded = $" {Normalize(answer)} ";
        return question.Answers.Any(a => padded.Contains($" {a} "));
    }

    /// <summary>Lowercase, punctuation to spaces, single spaces, no leading article.</summary>
    public static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        var normalized = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        foreach (var article in Articles)
        {
            if (normalized.StartsWith(article)) return normalized[article.Length..];
        }
        return normalized;
    }
}
