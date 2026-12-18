namespace PrintFlow.Identity.Application;

public sealed record AccountInfo(Guid Id, string Email, string DisplayName, IReadOnlyList<string> Roles);

public sealed record AuthenticatedAccount(AccountInfo Account, IssuedToken Token);

public sealed record RegistrationOutcome(AccountInfo? Account, IReadOnlyDictionary<string, string[]> Errors);

public sealed record RegisterResult(AuthenticatedAccount? Session, IReadOnlyDictionary<string, string[]> Errors);

/// <summary>
/// Port to the account store (ASP.NET Identity + database + outbox). The application layer
/// depends on this interface only; the adapter lives in Infrastructure.
/// </summary>
public interface IAccountGateway
{
    /// <summary>Creates a customer account and announces it to other services in the same transaction.</summary>
    Task<RegistrationOutcome> RegisterCustomerAsync(string email, string password, string displayName, CancellationToken ct = default);

    /// <summary>Returns the account if the password is correct (counting failures towards lockout), otherwise null.</summary>
    Task<AccountInfo?> CheckCredentialsAsync(string email, string password, CancellationToken ct = default);

    Task<AccountInfo?> FindAsync(Guid userId, CancellationToken ct = default);
}
