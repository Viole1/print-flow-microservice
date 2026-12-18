using MassTransit;
using Microsoft.AspNetCore.Identity;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Contracts;
using PrintFlow.Identity.Application;

namespace PrintFlow.Identity.Infrastructure;

/// <summary>ASP.NET Identity adapter for <see cref="IAccountGateway"/>.</summary>
public sealed class IdentityAccountGateway(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    IdentityServiceDbContext db,
    IPublishEndpoint publisher) : IAccountGateway
{
    public async Task<RegistrationOutcome> RegisterCustomerAsync(
        string email, string password, string displayName, CancellationToken ct = default)
    {
        var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName };

        // One transaction for the user, its role and the UserRegistered outbox message (FR-01:
        // the Customer role is assigned on registration; Operator exists only through seeding).
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return Failed(created);
        }

        var inRole = await users.AddToRoleAsync(user, Roles.Customer);
        if (!inRole.Succeeded)
        {
            return Failed(inRole);
        }

        await publisher.Publish(new UserRegistered(user.Id, email, displayName, DateTimeOffset.UtcNow), ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new RegistrationOutcome(
            new AccountInfo(user.Id, email, displayName, [Roles.Customer]),
            new Dictionary<string, string[]>());
    }

    public async Task<AccountInfo?> CheckCredentialsAsync(string email, string password, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            return null;
        }

        var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        return result.Succeeded ? await ToAccountAsync(user) : null;
    }

    public async Task<AccountInfo?> FindAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is null ? null : await ToAccountAsync(user);
    }

    private async Task<AccountInfo> ToAccountAsync(ApplicationUser user) =>
        new(user.Id, user.Email!, user.DisplayName, (await users.GetRolesAsync(user)).ToArray());

    private static RegistrationOutcome Failed(IdentityResult result) =>
        new(null, result.Errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
}
