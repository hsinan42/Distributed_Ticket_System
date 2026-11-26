using IdentityService.Domain.Entities;

namespace IdentityService.Business.Abstractions;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <returns>False when the email address is already registered.</returns>
    Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default);
}

public interface IPasswordService
{
    string Hash(User user, string password);

    bool Verify(User user, string password);

    /// <summary>Spends the same time as a real verification, so unknown emails are not detectable by timing.</summary>
    void VerifyDummy(string password);
}

public interface ITokenIssuer
{
    (string Token, DateTimeOffset ExpiresAt) Issue(User user);
}
