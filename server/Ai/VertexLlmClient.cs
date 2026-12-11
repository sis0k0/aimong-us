using Google.Cloud.AIPlatform.V1;
using Microsoft.Extensions.Options;

namespace AImongUs.Server.Ai;

/// <summary>
/// Gemini on Vertex AI. Authenticates with Application Default Credentials: the service account on
/// Cloud Run, or `gcloud auth application-default login` locally. No API key is involved.
/// </summary>
public sealed class VertexLlmClient(IOptions<LlmOptions> options, ILogger<VertexLlmClient> logger) : ILlmClient
{
    private readonly LlmOptions _options = options.Value;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private PredictionServiceClient? _client;
    private bool _unavailable;

    public async Task<string?> CompleteAsync(string system, string prompt, CancellationToken cancellationToken = default, int maxTokens = 200, bool json = false)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.ProjectId)) return null;

        var client = await GetClientAsync(cancellationToken);
        if (client is null) return null;

        var request = new GenerateContentRequest
        {
            Model = $"projects/{_options.ProjectId}/locations/{_options.Location}/publishers/google/models/{_options.Model}",
            SystemInstruction = new Content { Parts = { new Part { Text = system } } },
            Contents = { new Content { Role = "user", Parts = { new Part { Text = prompt } } } },
            GenerationConfig = new GenerationConfig
            {
                Temperature = 1.0f,
                MaxOutputTokens = maxTokens,
                ResponseMimeType = json ? "application/json" : "text/plain",
            },
        };

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
            var response = await client.GenerateContentAsync(request, timeout.Token);
            var text = string.Concat(response.Candidates.FirstOrDefault()?.Content?.Parts.Select(p => p.Text) ?? []);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "LLM call failed; the AI will use a canned reply.");
            return null;
        }
    }

    private async Task<PredictionServiceClient?> GetClientAsync(CancellationToken cancellationToken)
    {
        if (_client is not null || _unavailable) return _client;

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_client is not null || _unavailable) return _client;
            var endpoint = _options.Location == "global"
                ? "aiplatform.googleapis.com"
                : $"{_options.Location}-aiplatform.googleapis.com";
            _client = await new PredictionServiceClientBuilder { Endpoint = endpoint }.BuildAsync(cancellationToken);
            return _client;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usually missing credentials on a dev machine. Don't retry on every turn.
            _unavailable = true;
            logger.LogWarning(ex, "Vertex AI is unavailable (no Google credentials?). The AI will use canned replies.");
            return null;
        }
        finally
        {
            _initLock.Release();
        }
    }
}
