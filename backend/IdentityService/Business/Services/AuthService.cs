using IdentityService.Business.Abstractions;
using IdentityService.Business.DTOs;
using IdentityService.Domain.Entities;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Errors;

namespace IdentityService.Business.Services;

public sealed class AuthService(
    IUserRepository users,
    IPasswordService passwords,
    ITokenIssuer tokens)
{
    public async Task<AuthResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = new User(request.Email, request.DisplayName, Roles.Customer);
        user.SetPasswordHash(passwords.Hash(user, request.Password));

        // The unique index decides, so two parallel registrations cannot both succeed.
        if (!await users.TryAddAsync(user, cancellationToken))
            throw new ConflictException("Bu e-posta adresi zaten kayıtlı.");

        return CreateResult(user);
    }

    public async Task<AuthResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        if (user is null)
        {
            passwords.VerifyDummy(request.Password);
            throw InvalidCredentials();
        }

        if (!passwords.Verify(user, request.Password))
            throw InvalidCredentials();

        return CreateResult(user);
    }

    public async Task<UserDto> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");

        return ToDto(user);
    }

    private static UnauthorizedException InvalidCredentials()
        => new("E-posta veya şifre hatalı.");

    private AuthResult CreateResult(User user)
    {
        var (token, expiresAt) = tokens.Issue(user);
        return new AuthResult(token, expiresAt, ToDto(user));
    }

    private static UserDto ToDto(User user) => new(user.Id, user.Email, user.DisplayName, user.Role);
}
