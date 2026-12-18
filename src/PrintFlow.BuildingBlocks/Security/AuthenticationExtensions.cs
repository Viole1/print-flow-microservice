using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace PrintFlow.BuildingBlocks.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "printflow";
    public string Audience { get; set; } = "printflow";
    public int LifetimeDays { get; set; } = 7;
}

/// <summary>The session token is an HttpOnly cookie, so the browser-facing Web app keeps working through the gateway.</summary>
public static class AuthCookie
{
    public const string Name = "PrintFlow.Auth";
}

public static class AuthenticationExtensions
{
    /// <summary>
    /// Every service validates the same stateless JWT (shared symmetric key) taken from the
    /// <see cref="AuthCookie.Name"/> cookie or the Authorization header, so no service needs a
    /// round trip to Identity per request.
    /// </summary>
    public static IServiceCollection AddPrintFlowAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        var options = ReadOptions(configuration);
        services.AddSingleton(options);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(bearer =>
            {
                bearer.TokenValidationParameters = CreateValidationParameters(options);
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        context.Token ??= context.Request.Cookies[AuthCookie.Name];
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static JwtOptions ReadOptions(IConfiguration configuration)
    {
        var options = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            throw new InvalidOperationException("Jwt:SigningKey is not configured (set the Jwt__SigningKey environment variable).");
        }

        if (Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes long.");
        }

        return options;
    }

    public static TokenValidationParameters CreateValidationParameters(JwtOptions options) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
        ClockSkew = TimeSpan.FromMinutes(1)
    };
}
