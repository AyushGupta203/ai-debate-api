using AIDebate.Api.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using AIDebate.Api.Dtos;

namespace AIDebate.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DebateController : ControllerBase
{
    private readonly DebateOrchestrator _debateOrchestrator;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DebateController> _logger;

    public DebateController(
        DebateOrchestrator debateOrchestrator,
        IServiceScopeFactory scopeFactory,
        ILogger<DebateController> logger)
    {
        _debateOrchestrator = debateOrchestrator;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateDebateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length < 10)
        {
            return BadRequest(new { error = "Question must be at least 10 characters long to start a debate." });
        }
        if (request.Question.Length > 300)
        {
            return BadRequest(new { error = "Question must not exceed 300 characters." });
        }

        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

        
        var debateId = await _debateOrchestrator.StartAsync(request.Question, userId);

      
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var orch = scope.ServiceProvider.GetRequiredService<DebateOrchestrator>();
            try
            {
                await orch.ExecuteAsync(debateId, request.Question, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Debate {DebateId} failed", debateId);
            }
        });

        return Accepted(new { id = debateId });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetDebate(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (userId == null)
        {
            return Unauthorized(new { error = "User not authenticated." });
        }

        var actualId = Guid.Parse(userId);

        var result = await _debateOrchestrator.GetDebateAsync(id);

        if (result == null)
        {
            return NotFound(new { error = "Debate not found." });
        }

        if (result.UserId != actualId)
            return StatusCode(403, new { error = "You do not have permission to view this debate." });

        return Ok(result);
    }
}