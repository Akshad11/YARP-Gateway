namespace UserService.DTOs;

public sealed record UserResponse(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    DateTime CreatedAt);

public sealed record CreateUserRequest(
    string FullName,
    string Email,
    string Role,
    string? Password);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record RegisterRequest(
    string FullName,
    string Email,
    string Password);

public sealed record AuthResponse(
    string Token,
    Guid UserId,
    string FullName,
    string Email,
    string Role,
    DateTime ExpiresAt);
