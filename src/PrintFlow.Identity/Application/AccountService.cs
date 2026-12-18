namespace PrintFlow.Identity.Application;

/// <summary>Registration, login and profile use cases; issues the session token after a successful sign-in.</summary>
public sealed class AccountService(IAccountGateway accounts, JwtTokenService tokens)
{
    public async Task<RegisterResult> RegisterAsync(string email, string password, string displayName, CancellationToken ct = default)
    {
        var outcome = await accounts.RegisterCustomerAsync(email, password, displayName, ct);
        return outcome.Account is null
            ? new RegisterResult(null, outcome.Errors)
            : new RegisterResult(new AuthenticatedAccount(outcome.Account, tokens.Issue(outcome.Account)), outcome.Errors);
    }

    public async Task<AuthenticatedAccount?> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        var account = await accounts.CheckCredentialsAsync(email, password, ct);
        return account is null ? null : new AuthenticatedAccount(account, tokens.Issue(account));
    }

    public Task<AccountInfo?> GetAsync(Guid userId, CancellationToken ct = default) => accounts.FindAsync(userId, ct);
}
