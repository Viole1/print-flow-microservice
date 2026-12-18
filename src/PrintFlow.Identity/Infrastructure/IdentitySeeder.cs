using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PrintFlow.BuildingBlocks.Security;

namespace PrintFlow.Identity.Infrastructure;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, CancellationToken ct = default)
    {
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole(role));
            }
        }

        var operatorEmail = configuration["Seed:Operator:Email"];
        var operatorPassword = configuration["Seed:Operator:Password"];
        if (string.IsNullOrWhiteSpace(operatorEmail) || string.IsNullOrWhiteSpace(operatorPassword))
        {
            logger.LogWarning("Seed:Operator:Email / Seed:Operator:Password are not configured; no operator account was seeded.");
            return;
        }

        var existing = await userManager.FindByEmailAsync(operatorEmail);
        if (existing is null)
        {
            var operatorUser = new ApplicationUser
            {
                UserName = operatorEmail,
                Email = operatorEmail,
                EmailConfirmed = true,
                DisplayName = "Operator"
            };

            var result = await userManager.CreateAsync(operatorUser, operatorPassword);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(operatorUser, Roles.Operator);
                logger.LogInformation("Seeded initial operator account {Email}", operatorEmail);
            }
            else
            {
                logger.LogError("Failed to seed operator account: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
