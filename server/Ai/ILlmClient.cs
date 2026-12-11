namespace AImongUs.Server.Ai;

public interface ILlmClient
{
    /// <summary>Returns the model's text reply, or null if the LLM is disabled, unavailable or fails.</summary>
    /// <param name="maxTokens">Output budget. Short chat lines need little; drawings need more.</param>
    /// <param name="json">Ask the model to reply with JSON only.</param>
    Task<string?> CompleteAsync(string system, string prompt, CancellationToken cancellationToken = default, int maxTokens = 200, bool json = false);
}
