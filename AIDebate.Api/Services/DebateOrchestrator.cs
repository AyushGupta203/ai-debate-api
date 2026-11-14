using AIDebate.Api.Data;
using AIDebate.Api.Dtos;
using AIDebate.Api.Models;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace AIDebate.Api.Services;

public class DebateOrchestrator
{
    private readonly ILlmService _llm;
    private readonly AppDbContext _db;
    private readonly IWebSearchService _searchService;

    public DebateOrchestrator(ILlmService llm, AppDbContext db, IWebSearchService searchService)
    {
        _llm = llm;
        _db = db;
        _searchService = searchService;
    }

    

    private (string content, string summary) ParseResponse(string rawResponse)
    {
        var delimiter = "### SUMMARY ###";
        var parts = rawResponse.Split(delimiter);

        string content = parts[0].Trim();
        string summary = parts.Length > 1 ? parts[1].Trim() : "No summary generated.";

        return (content, summary);
    }

    private string ExtractJson(string raw)
    {
          var match = Regex.Match(raw, @"```(?:json)?\s*(\{.*?\})\s*```");
        if (match.Success)
        {
            return match.Groups[1].Value.Trim();
        }
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if(start>=0 && end>start)
        {
            return raw.Substring(start, end - start + 1);
        }
        return raw;

    }

    public async Task<DebateResponseDto> RunAsync(string question)
    {
        var debate = new Debate
        {
            Question = question,
            Status = "running",
            UserId = null
        };
        _db.Debates.Add(debate);
        await _db.SaveChangesAsync();

        try
        {
            var proSystemPrompt = @"You are an expert PRO debater.
                Write a strong argument FOR the motion using logical reasoning and real-world facts. 
                Do NOT hallucinate. Keep your response strictly under 180 words.
                At the very end of your response, write exactly '### SUMMARY ###' and then provide a 2-3 sentence summary.";

            var conSystemPrompt = @"You are an expert CON debater. 
                Write a strong argument AGAINST the motion using logical reasoning and real-world facts. 
                Do NOT hallucinate. Keep your response strictly under 180 words.
                At the very end of your response, write exactly '### SUMMARY ###' and then provide a 2-3 sentence summary.";

            // ==========================================
            // ROUND 1: OPENINGS (Parallel Execution)
            // ==========================================
            var proOpenTask = _llm.CallAsync("groq/openai/gpt-oss-120b", proSystemPrompt, question);
            var conOpenTask = _llm.CallAsync("groq/openai/gpt-oss-20b", conSystemPrompt, question);
            var searchTask = _searchService.SearchAsync(question);

            await Task.WhenAll(proOpenTask, conOpenTask, searchTask);

            var proOpenRaw = await proOpenTask;
            var conOpenRaw = await conOpenTask;
            var searchResultsRaw = await searchTask;

            var (proOpenContent, proOpenSummary) = ParseResponse(proOpenRaw);
            var (conOpenContent, conOpenSummary) = ParseResponse(conOpenRaw);

            _db.Turns.Add(new Turn { DebateId = debate.Id, Side = "pro", Phase = "opening", Content = proOpenContent, Summary = proOpenSummary });
            _db.Turns.Add(new Turn { DebateId = debate.Id, Side = "con", Phase = "opening", Content = conOpenContent, Summary = conOpenSummary });
            await _db.SaveChangesAsync();

            // ==========================================
            // ROUND 2: REBUTTALS (Cross-Examination)
            // ==========================================
            // PRO ko CON ka argument dikhao, aur CON ko PRO ka argument dikhao
            var proRebuttalUserContent = $@"The motion is: {question}.
            Your opponent (CON) argued: {conOpenContent}
            Write a strong rebuttal countering their points. Max 150 words.
            At the very end, write '### SUMMARY ###' followed by a 2-3 sentence summary.";

            var conRebuttalUserContent = $@"The motion is: {question}.
            Your opponent (PRO) argued: {proOpenContent}
            Write a strong rebuttal countering their points. Max 150 words.
            At the very end, write '### SUMMARY ###' followed by a 2-3 sentence summary.";

            var proRebuttalTask = _llm.CallAsync("groq/openai/gpt-oss-120b", proSystemPrompt, proRebuttalUserContent);
            var conRebuttalTask = _llm.CallAsync("groq/openai/gpt-oss-20b", conSystemPrompt, conRebuttalUserContent);

            await Task.WhenAll(proRebuttalTask, conRebuttalTask);

            var proRebuttalRaw = await proRebuttalTask;
            var conRebuttalRaw = await conRebuttalTask;

            var (proRebuttalContent, proRebuttalSummary) = ParseResponse(proRebuttalRaw);
            var (conRebuttalContent, conRebuttalSummary) = ParseResponse(conRebuttalRaw);

            _db.Turns.Add(new Turn { DebateId = debate.Id, Side = "pro", Phase = "rebuttal", Content = proRebuttalContent, Summary = proRebuttalSummary });
            _db.Turns.Add(new Turn { DebateId = debate.Id, Side = "con", Phase = "rebuttal", Content = conRebuttalContent, Summary = conRebuttalSummary });
            await _db.SaveChangesAsync();

            // ==========================================
            // 3. CRITIC (With Full Debate & Live Data)
            // ==========================================
            var criticSystemPrompt = @"You are an expert Debate Critic.
                Analyze both sides (Openings and Rebuttals) and point out logical fallacies or weak evidence  Max 250 words.
                I have provided LIVE WEB DATA below. You MUST use this data to fact-check the arguments.
                At the very end of your response, write exactly '### SUMMARY ###' and then provide a 2-3 sentence summary.";

            var criticUserContent = $@"
                The motion is: {question}.
                
                PRO Opening: {proOpenContent}
                CON Opening: {conOpenContent}
                PRO Rebuttal: {proRebuttalContent}
                CON Rebuttal: {conRebuttalContent}
                
                === LIVE WEB DATA (Use this to verify facts) ===
                {searchResultsRaw}
                ===============================================";
                
            var criticRaw = await _llm.CallAsync("groq/openai/gpt-oss-20b", criticSystemPrompt, criticUserContent);
            var (criticContent, criticSummary) = ParseResponse(criticRaw);

            _db.Turns.Add(new Turn { DebateId = debate.Id, Side = "critic", Phase = "critique", Content = criticContent, Summary = criticSummary });
            await _db.SaveChangesAsync();

            // ==========================================
            // 4. DECISION HELPER (Expert Advisor)
            // ==========================================
            var helperSystemPrompt = @"You are an Expert AI Decision Advisor. 
                Your goal is to help the user make a clear, informed decision. 
                You have the full debate transcript, the Critic's analysis, and Live Web Data. 
                
                Synthesize everything and provide the BEST POSSIBLE ADVICE.

                Return ONLY a valid JSON object with these exact keys:
                - 'outcome': (string) Your direct recommendation. E.g., 'Go for it', 'Avoid it', 'Proceed with caution'.
                - 'confidence': (double) A number from 0 to 10.
                - 'summary': (string) A natural paragraph (max 5 sentences) with your recommendation, confidence score, why you deducted points, and a disclaimer.";

            var helperUserContent = $@"
                The user's topic: {question}.
                
                PRO Summary: {proOpenSummary} | PRO Rebuttal: {proRebuttalSummary}
                CON Summary: {conOpenSummary} | CON Rebuttal: {conRebuttalSummary}
                Critic Analysis: {criticSummary}
                
                Live Web Data: {searchResultsRaw}";

            var helperContent = await _llm.CallAsync("groq/openai/gpt-oss-120b", helperSystemPrompt, helperUserContent);

            var cleanJson = ExtractJson(helperContent);
            var helperDto = JsonSerializer.Deserialize<JudgeResponseDto>(
                cleanJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (helperDto == null)
                throw new Exception("Failed to deserialize helper response");

            var verdict = new Verdict
            {
                DebateId = debate.Id,
                Outcome = helperDto.Outcome,
                Summary = helperDto.Summary,
                Confidence = helperDto.Confidence
            };

            _db.Verdicts.Add(verdict);
            debate.Status = "completed";
            await _db.SaveChangesAsync();

            return await BuildResponseAsync(debate.Id);
        }
        catch
        {
            debate.Status = "failed";
            await _db.SaveChangesAsync();
            throw;
        }
    }

    private async Task<DebateResponseDto> BuildResponseAsync(Guid debateId)
    {
        var debate = await _db.Debates.FindAsync(debateId);
        
        var turns = await _db.Turns.Where(t => t.DebateId == debateId).OrderBy(t => t.CreatedAt).ToListAsync();

        var verdict = _db.Verdicts.FirstOrDefault(v => v.DebateId == debateId);

        return new DebateResponseDto
        {
            Id = debate!.Id,
            Question = debate.Question,
            Status = debate.Status,
            Turns = turns.Select(t => new TurnDto
            {
                Side = t.Side,
                Phase = t.Phase,
                Content = t.Content,
                Summary = t.Summary
            }).ToList(),
            Verdict = verdict == null ? null : new VerdictDto
            {
                Outcome = verdict.Outcome,
                Summary = verdict.Summary,
                Confidence = verdict.Confidence
            }
        };
    }

    public async Task<DebateResponseDto?> GetDebateAsync(Guid debateId)
    {
        var debate = await _db.Debates.FindAsync(debateId);
        if (debate == null) return null;

        return await BuildResponseAsync(debateId);
    }
}