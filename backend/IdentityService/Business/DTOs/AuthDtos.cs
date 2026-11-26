using System.ComponentModel.DataAnnotations;

namespace IdentityService.Business.DTOs;

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(200)] string Email,
    [Required, StringLength(80, MinimumLength = 2)] string DisplayName,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public sealed record LoginRequest(
    [Required, StringLength(200)] string Email,
    [Required, StringLength(100)] string Password);

public sealed record UserDto(Guid Id, string Email, string DisplayName, string Role);

public sealed record AuthResult(string Token, DateTimeOffset ExpiresAt, UserDto User);
