using IdentityService.Business.Abstractions;
using IdentityService.Domain.Entities;
using Ticketing.Shared.Auth;

namespace IdentityService.Infrastructure.Configuration;

public static class AdminSeeder
{
    /// <summary>Creates the administrator from Admin:Email and Admin:Password if it does not exist yet.</summary>
    public static async Task SeedAdminAsync(this WebApplication app)
    {
        var email = app.Configuration["Admin:Email"];
        var password = app.Configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        if (password.Length < 8)
            throw new InvalidOperationException("Admin:Password must be at least 8 characters.");

        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordService>();

        if (await users.FindByEmailAsync(User.NormalizeEmail(email)) is not null)
            return;

        var admin = new User(email, "Yönetici", Roles.Admin);
        admin.SetPasswordHash(passwords.Hash(admin, password));

        if (await users.TryAddAsync(admin))
            app.Logger.LogInformation("Administrator account created.");
    }
}
