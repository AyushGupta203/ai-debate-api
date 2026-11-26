using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using AIDebate.Api.Data;
using AIDebate.Api.Models;
using AIDebate.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace AIDebate.Api.Services;

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext dbContext, IConfiguration configuration, ILogger<AuthService> logger)
    {
        _db = dbContext;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> RegisterAsync(RegisterDto dto)
    {
        _logger.LogInformation("Register attempt for {Email}", dto.Email);

        var existingUser = await _db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);

        if (existingUser != null)
        {
            _logger.LogWarning("Registration failed for {Email}: User already exists", dto.Email);
            return null;
        }

        var newUser = new User
        {
            Name = dto.Name,
            Email = dto.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();
        _logger.LogInformation("User registered successfully. Id: {UserId}", newUser.Id);

        return GenerateJwtToken(newUser);
    }

    public async Task<string?> LoginAsync(LoginDto dto)
    {
        _logger.LogInformation("Login attempt for {Email}", dto.Email);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (user == null)
        {
            _logger.LogWarning("Login failed for {Email}: User not found", dto.Email);
            return null;
        }

        if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
        {
            _logger.LogWarning("Login failed for {Email}: Invalid password", dto.Email);
            return null;
        }

        return GenerateJwtToken(user);
    }

    private string GenerateJwtToken(User user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!)
        };
        
        var Key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["JwtSettings:Secret"]!));

        var creds = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["JwtSettings:Issuer"],
            audience: _configuration["JwtSettings:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(Convert.ToDouble(_configuration["JwtSettings:ExpiryMinutes"])),
            signingCredentials: creds 
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}