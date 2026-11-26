
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace AIDebate.Api.Services;

public class OpenRouterLlmService : ILlmService
{
    private const int MaxRetries = 3;
    private const int MaxOutputTokens = 2500;

    private readonly HttpClient _http;
    private readonly ILogger<OpenRouterLlmService> _logger;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public OpenRouterLlmService(
        HttpClient http,
        ILogger<OpenRouterLlmService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public Task<string> CallAsync(
        string modelName,
        string systemPrompt,
        string userContent)
    {
        return CallAsync(
            modelName,
            systemPrompt,
            userContent,
            CancellationToken.None);
    }

    public async Task<string> CallAsync(
        string modelName,
        string systemPrompt,
        string userContent,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelName);
        ArgumentNullException.ThrowIfNull(systemPrompt);
        ArgumentNullException.ThrowIfNull(userContent);

        var payload = new
        {
            model = modelName,
            instructions = systemPrompt,
            input = userContent,
            max_output_tokens = MaxOutputTokens,
            stream = false
        };

        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var content = JsonContent.Create(
                    payload,
                    options: JsonOptions);
_logger.LogInformation(
    "OpenRouter auth diagnostic: HeaderPresent={Present}, Scheme={Scheme}",
    _http.DefaultRequestHeaders.Authorization != null,
    _http.DefaultRequestHeaders.Authorization?.Scheme ?? "None");

using var response = await _http.PostAsync(
    "responses",
    content,
    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                if (IsTransient(response.StatusCode) &&
                    attempt < MaxRetries)
                {
                    var delay = GetRetryDelay(response, attempt);

                    _logger.LogWarning(
                        "OpenRouter returned HTTP {Status} for {Model}. " +
                        "Retry {Attempt}/{MaxRetries} in {Delay}.",
                        (int)response.StatusCode,
                        modelName,
                        attempt,
                        MaxRetries,
                        delay);

                    await Task.Delay(delay, cancellationToken);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError(
                        "OpenRouter request failed. Model={Model}, Status={Status}",
                        modelName,
                        (int)response.StatusCode);

                    throw new HttpRequestException(
                        $"OpenRouter returned HTTP {(int)response.StatusCode}: {body}",
                        null,
                        response.StatusCode);
                }

                return ExtractContent(body, modelName);
            }
            catch (HttpRequestException ex)
                when (attempt < MaxRetries &&
                      (ex.StatusCode is null ||
                       IsTransient(ex.StatusCode.Value)))
            {
                var delay = TimeSpan.FromSeconds(
                    Math.Pow(2, attempt));

                _logger.LogWarning(
                    ex,
                    "OpenRouter HTTP/network error. Model={Model}, " +
                    "Retry={Attempt}/{MaxRetries}",
                    modelName,
                    attempt,
                    MaxRetries);

                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested &&
                      attempt < MaxRetries)
            {
                var delay = TimeSpan.FromSeconds(
                    Math.Pow(2, attempt));

                _logger.LogWarning(
                    "OpenRouter request timed out. Model={Model}, " +
                    "Retry={Attempt}/{MaxRetries}",
                    modelName,
                    attempt,
                    MaxRetries);

                await Task.Delay(delay, cancellationToken);
            }
        }

        throw new InvalidOperationException(
            $"OpenRouter failed after {MaxRetries} attempts.");
    }

    private string ExtractContent(string body, string model)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.TryGetProperty("error", out var error) &&
            error.ValueKind is not JsonValueKind.Null)
        {
            throw new InvalidOperationException(
                $"OpenRouter API error: {error}");
        }

        if (!root.TryGetProperty("output", out var output) ||
            output.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "Invalid OpenRouter response: missing output array.");
        }

        var result = new StringBuilder();

        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("type", out var type) ||
                type.GetString() != "message")
            {
                continue;
            }

            if (!item.TryGetProperty("content", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("type", out var partType) &&
                    partType.GetString() == "output_text" &&
                    part.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.String)
                {
                    result.Append(text.GetString());
                }
            }
        }

        var answer = result.ToString();

        var status = root.TryGetProperty("status", out var statusElement)
            ? statusElement.GetString()
            : null;

        if (!string.Equals(status, "completed",
                StringComparison.OrdinalIgnoreCase))
        {
            var reason = root.TryGetProperty(
                "incomplete_details", out var details)
                ? details.ToString()
                : "No additional details";

            throw new InvalidOperationException(
                $"OpenRouter response was not completed. " +
                $"Status={status}, Details={reason}");
        }

        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new InvalidOperationException(
                $"Empty response from OpenRouter. Model={model}");
        }

        _logger.LogInformation(
            "OpenRouter success. Model={Model}, Characters={Length}",
            model,
            answer.Length);

        return answer;
    }

    private static bool IsTransient(HttpStatusCode code)
    {
        return code == HttpStatusCode.RequestTimeout ||
               code == HttpStatusCode.TooManyRequests ||
               (int)code >= 500;
    }

    private static TimeSpan GetRetryDelay(
        HttpResponseMessage response,
        int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;

        if (retryAfter?.Delta is { } delta)
            return ClampDelay(delta);

        if (retryAfter?.Date is { } date)
            return ClampDelay(date - DateTimeOffset.UtcNow);

        return TimeSpan.FromSeconds(Math.Pow(2, attempt));
    }

    private static TimeSpan ClampDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.Zero)
            return TimeSpan.Zero;

        return delay > TimeSpan.FromSeconds(60)
            ? TimeSpan.FromSeconds(60)
            : delay;
    }
}
