using System.Text;
using System.Text.Json;

namespace AIDebate.Api.Services;

public class TavilySearchService : IWebSearchService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public TavilySearchService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
      
        _apiKey = config["Tavily:ApiKey"] ?? throw new Exception("Tavily API key is missing.");
    }

    public async Task<string> SearchAsync(string query)
    {
        var requestBody = new
        {
            api_key = _apiKey,
            query = query,
            search_depth = "advanced",
            include_answer = true
            
        };

        var jsonBody = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync("https://api.tavily.com/search", content);

        if (!response.IsSuccessStatusCode)
        {
            var errorMsg = await response.Content.ReadAsStringAsync();
            throw new Exception($"Tavily API Error: {errorMsg}");
        }

        var jsonResponse = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(jsonResponse);

        var sb = new StringBuilder();

        if (doc.RootElement.TryGetProperty("answer", out var ans))
        {
            sb.AppendLine($"Live Web Answer : {ans.GetString()}");
        }

        var results = doc.RootElement.GetProperty("results");
        sb.AppendLine("\nTop Web Search Results:");

        int count = 0;
        foreach (var result in results.EnumerateArray())
        {
            if (count >= 10) break; 
            
            var title = result.GetProperty("title").GetString();
            var url = result.GetProperty("url").GetString(); // URL nikaala
            var snippet = result.GetProperty("content").GetString();
            
            
            sb.AppendLine($"- {title}: {snippet} (Source: {url})");
            count++;
        }

        return sb.ToString();
    }
}