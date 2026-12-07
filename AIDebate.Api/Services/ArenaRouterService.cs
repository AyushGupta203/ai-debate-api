namespace AIDebate.Api.Services;

public class ArenaRouterService : ILlmService
{
    private const string GroqPrefix = "groq/";
    private const string OpenRouterPrefix = "openrouter/";

    private const string GroqBackup =
        "groq/openai/gpt-oss-120b";

    private const string OpenRouterBackup =
        "baidu/ernie-5.5-flash-preview:free";

    private readonly GroqLlmService _groq;
    private readonly OpenRouterLlmService _openRouter;
    private readonly ILogger<ArenaRouterService> _logger;

    public ArenaRouterService(
        GroqLlmService groq,
        OpenRouterLlmService openRouter,
        ILogger<ArenaRouterService> logger)
    {
        _groq = groq;
        _openRouter = openRouter;
        _logger = logger;
    }

    // Handles primary API call and fallback
    public async Task<string> CallAsync(
        string modelName,
        string systemPrompt,
        string userContent)
    {
        if (string.IsNullOrWhiteSpace(modelName))
        {
            throw new ArgumentException(
                "Model name cannot be empty.");
        }

        modelName = modelName.Trim();

        try
        {
            return await CallProviderAsync(
                modelName,
                systemPrompt,
                userContent);
        }
        catch (HttpRequestException ex)
        {
            string fallbackModel;

            // If Groq fails, use OpenRouter
            if (modelName.StartsWith(
                GroqPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                fallbackModel = OpenRouterBackup;
            }
            // If OpenRouter fails, use Groq
            else
            {
                fallbackModel = GroqBackup;
            }

            _logger.LogWarning(
                "Model {PrimaryModel} failed. " +
                "Status: {StatusCode}. Using backup {FallbackModel}",
                modelName,
                ex.StatusCode,
                fallbackModel);

            return await CallProviderAsync(
                fallbackModel,
                systemPrompt,
                userContent);
        }
    }

    // Selects provider and delegates the API call
    private async Task<string> CallProviderAsync(
        string modelName,
        string systemPrompt,
        string userContent)
    {
        // Groq provider
        if (modelName.StartsWith(
            GroqPrefix,
            StringComparison.OrdinalIgnoreCase))
        {
            var actualModel =
                modelName[GroqPrefix.Length..];

            return await _groq.CallAsync(
                actualModel,
                systemPrompt,
                userContent);
        }

        // Remove explicit OpenRouter prefix
        if (modelName.StartsWith(
            OpenRouterPrefix,
            StringComparison.OrdinalIgnoreCase))
        {
            modelName =
                modelName[OpenRouterPrefix.Length..];
        }

        // OpenRouter provider
        return await _openRouter.CallAsync(
            modelName,
            systemPrompt,
            userContent);
    }
}