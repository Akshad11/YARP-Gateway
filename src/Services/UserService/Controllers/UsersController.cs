using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UserService.Domain;
using UserService.DTOs;
using UserService.Repositories;

namespace UserService.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(
    IUserRepository repository,
    IPasswordHasher<User> passwordHasher,
    ILogger<UsersController> logger) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<List<UserResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<UserResponse>>> GetAll(CancellationToken ct)
    {
        Response.Headers["X-Source"] = "Database";
        var entities = await repository.GetAllAsync(ct);
        var users = entities
            .Select(u => new UserResponse(u.Id, u.FullName, u.Email, u.Role, u.CreatedAt))
            .ToList();

        return Ok(users);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponse>> GetById(Guid id, CancellationToken ct)
    {
        if (!User.IsInRole("Admin"))
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var callerId) || id != callerId)
            {
                return Forbid();
            }
        }

        Response.Headers["X-Source"] = "Database";
        var u = await repository.GetByIdAsync(id, ct);
        if (u is null)
        {
            return NotFound();
        }

        return Ok(new UserResponse(u.Id, u.FullName, u.Email, u.Role, u.CreatedAt));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserResponse>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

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
            Role = string.IsNullOrWhiteSpace(request.Role) ? "Customer" : request.Role.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        entity.PasswordHash = passwordHasher.HashPassword(entity, string.IsNullOrWhiteSpace(request.Password) ? "Password123!" : request.Password);

        await repository.AddAsync(entity, ct);

        logger.LogInformation("Created user {UserId} ({Email}).", entity.Id, entity.Email);

        var response = new UserResponse(
            entity.Id,
            entity.FullName,
            entity.Email,
            entity.Role,
            entity.CreatedAt);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateUserRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            errors[nameof(request.FullName)] = ["Full name is required."];
        }
        if (string.IsNullOrWhiteSpace(request.Email) || !MailAddress.TryCreate(request.Email.Trim(), out _))
        {
            errors[nameof(request.Email)] = ["A valid email address is required."];
        }
        if (string.IsNullOrWhiteSpace(request.Role))
        {
            errors[nameof(request.Role)] = ["Role is required."];
        }
        return errors;
    }
}
