using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UserService.Domain;
using UserService.DTOs;
using UserService.Repositories;
using UserService.Services;

namespace UserService.Controllers;

[ApiController]
[EnableRateLimiting("auth-strict")]
[Route("api/auth")]
public sealed class AuthController(
    IUserRepository repository,
    JwtTokenService tokenService,
    IPasswordHasher<User> passwordHasher,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Invalid credentials",
                Detail = "Email and password are required.",
                Status = StatusCodes.Status401Unauthorized
            });
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await repository.GetByEmailAsync(normalizedEmail, ct);
        if (user is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Invalid credentials",
                Detail = "Invalid email or password.",
                Status = StatusCodes.Status401Unauthorized
            });
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Invalid credentials",
                Detail = "Invalid email or password.",
                Status = StatusCodes.Status401Unauthorized
            });
        }

        var (token, expiresAt) = tokenService.GenerateToken(user);
        logger.LogInformation("User {UserId} ({Role}) authenticated via JWT.", user.Id, user.Role);

        return Ok(new AuthResponse(token, user.Id, user.FullName, user.Email, user.Role, expiresAt));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.FullName))
            errors[nameof(request.FullName)] = ["Full name is required."];
        if (string.IsNullOrWhiteSpace(request.Email) || !MailAddress.TryCreate(request.Email.Trim(), out _))
            errors[nameof(request.Email)] = ["A valid email address is required."];
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            errors[nameof(request.Password)] = ["Password must be at least 6 characters."];

        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await repository.ExistsByEmailAsync(normalizedEmail, ct))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(request.Email)] = ["A user with this email already exists."]
            }));
        }

        var entity = new User
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = "Customer",
            CreatedAt = DateTime.UtcNow
        };
        entity.PasswordHash = passwordHasher.HashPassword(entity, request.Password);

        await repository.AddAsync(entity, ct);

        var (token, expiresAt) = tokenService.GenerateToken(entity);
        logger.LogInformation("Registered new user {UserId} ({Email}).", entity.Id, entity.Email);

        return StatusCode(
            StatusCodes.Status201Created,
            new AuthResponse(token, entity.Id, entity.FullName, entity.Email, entity.Role, expiresAt));
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            fullName = User.FindFirstValue(ClaimTypes.Name),
            email = User.FindFirstValue(ClaimTypes.Email),
            role = User.FindFirstValue(ClaimTypes.Role)
        });
    }
}
