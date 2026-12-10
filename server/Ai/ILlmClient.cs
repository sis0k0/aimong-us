namespace AImongUs.Server.Ai;

public interface ILlmClient
{
    /// <summary>Returns the model's text reply, or null if the LLM is disabled, unavailable or fails.</summary>
    Task<string?> CompleteAsync(string system, string prompt, CancellationToken cancellationToken = default);
}
