namespace AImongUs.Server.Ai;

/// <summary>Vertex AI settings, bound from the "Llm" section of appsettings.</summary>
public sealed class LlmOptions
{
    public const string Section = "Llm";

    /// <summary>Set false to always use canned answers (no LLM calls).</summary>
    public bool Enabled { get; set; } = true;
    public string ProjectId { get; set; } = "";
    /// <summary>"global" or a region such as "europe-west1".</summary>
    public string Location { get; set; } = "global";
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public int TimeoutSeconds { get; set; } = 10;
}
