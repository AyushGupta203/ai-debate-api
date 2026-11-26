using Microsoft.AspNetCore.Mvc;
using AIDebate.Api.Services;
using AIDebate.Api.Dtos;

namespace AIDebate.Api.Controllers;

[ApiController]
[Route("api/[controller]")]

public class UserController : ControllerBase
{
  private readonly AuthService _authService;

  public UserController(AuthService authService)
  {
    _authService = authService;
  }

  [HttpPost("register")]

  public  async Task<IActionResult> Register([FromBody] RegisterDto dto)
  {
    var token =  await _authService.RegisterAsync(dto);
    if(token == null)
    {
      return BadRequest(new { error = "User already exists." });
    }
    return Ok(new { token });
  }

  [HttpPost("login")]
  
  public async Task<IActionResult> LoginAsync([FromBody] LoginDto dto)
  {
    var token = await _authService.LoginAsync(dto);
    if(token == null)
    {
      return Unauthorized(new { error = "Invalid email or password." });
    }
    return Ok(new { token });
  }
}
