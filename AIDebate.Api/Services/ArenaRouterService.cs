
namespace AIDebate.Api.Services;

public class ArenaRouterService : ILlmService
{
    private const string GroqPrefix = "groq/";
    private const string OpenRouterPrefix = "openrouter/";

    private readonly GroqLlmService _groq;
    private readonly OpenRouterLlmService _openRouter;

    public ArenaRouterService(
        GroqLlmService groq,
        OpenRouterLlmService openRouter)
    {
        _groq = groq;
        _openRouter = openRouter;
    }

    public async Task<string> CallAsync(
        string modelName,
        string systemPrompt,
        string userContent)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            throw new ArgumentException("Model name cannot be empty.");

        if (modelName.StartsWith(
            GroqPrefix,
            StringComparison.OrdinalIgnoreCase))
        {
            var actualModel = modelName[GroqPrefix.Length..];

            return await _groq.CallAsync(
                actualModel,
                systemPrompt,
                userContent);
        }

        if (modelName.StartsWith(
            OpenRouterPrefix,
            StringComparison.OrdinalIgnoreCase))
        {
            var actualModel = modelName[OpenRouterPrefix.Length..];

            return await _openRouter.CallAsync(
                actualModel,
                systemPrompt,
                userContent);
        }

        // All unrecognised prefixes (anthropic/, google/, openai/, meta-llama/, etc.) go through OpenRouter.
        return await _openRouter.CallAsync(
            modelName,
            systemPrompt,
            userContent);
    }
}
