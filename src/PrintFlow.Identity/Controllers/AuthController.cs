using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Identity.Application;
using System.Security.Claims;

namespace PrintFlow.Identity.Controllers;

public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password);
public sealed record MeResponse(Guid Id, string Email, string DisplayName, IReadOnlyCollection<string> Roles);

/// <summary>
/// Registration/login. A successful call sets the session JWT in the HttpOnly
/// <see cref="AuthCookie.Name"/> cookie, which the browser-facing client sends on every later request
/// and which every service validates on its own.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AccountService accounts) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<MeResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var result = await accounts.RegisterAsync(request.Email, request.Password, request.DisplayName, ct);
        if (result.Session is null)
        {
            return ValidationProblem(new ValidationProblemDetails(result.Errors.ToDictionary(e => e.Key, e => e.Value)));
        }

        return Ok(SignIn(result.Session));
    }

    [HttpPost("login")]
    public async Task<ActionResult<MeResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var session = await accounts.LoginAsync(request.Email, request.Password, ct);
        return session is null ? Unauthorized() : Ok(SignIn(session));
    }

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(AuthCookie.Name);
        return Ok();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct)
    {
        var account = await accounts.GetAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), ct);
        return account is null
            ? Unauthorized()
            : Ok(new MeResponse(account.Id, account.Email, account.DisplayName, account.Roles.ToArray()));
    }

    private MeResponse SignIn(AuthenticatedAccount session)
    {
        Response.Cookies.Append(AuthCookie.Name, session.Token.Value, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Expires = session.Token.ExpiresAt
        });

        var account = session.Account;
        return new MeResponse(account.Id, account.Email, account.DisplayName, account.Roles.ToArray());
    }
}
