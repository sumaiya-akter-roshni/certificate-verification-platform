using System.Security.Claims;
using CertVerify.Application.Auth;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CertVerify.Api.Setup;

/// <summary>JWT bearer login and one policy per role, so endpoints say who may call them.</summary>
internal static class ApiAuthentication
{
    /// <summary>Issuers and Approvers (and Super Admin): staff who hand certificates to students.</summary>
    public const string IssuerOrApprover = "IssuerOrApprover";

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = AccessTokenValidation.Parameters(jwt.Value);
                bearer.Events = new JwtBearerEvents { OnTokenValidated = UseCurrentRolesAsync };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(StaffRoles.SuperAdmin, policy => policy.RequireRole(StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Issuer, policy => policy.RequireRole(StaffRoles.Issuer, StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Approver, policy => policy.RequireRole(StaffRoles.Approver, StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Auditor, policy => policy.RequireRole(StaffRoles.Auditor, StaffRoles.SuperAdmin))
            .AddPolicy(IssuerOrApprover, policy => policy.RequireRole(StaffRoles.Issuer, StaffRoles.Approver, StaffRoles.SuperAdmin));

        return services;
    }

    /// <summary>
    /// The token proves who it is for 15 minutes. What that person may do is asked from the database with every
    /// request, so a switched-off account or a removed role is out at once.
    /// </summary>
    private static async Task UseCurrentRolesAsync(TokenValidatedContext context)
    {
        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var roles = Guid.TryParse(identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? await auth.GetCurrentRolesAsync(userId, identity.FindFirst(AccessTokenValidation.StampClaim)?.Value ?? "", context.HttpContext.RequestAborted)
            : null;
        if (roles is null)
        {
            context.Fail("This access token does not work any more.");
            return;
        }

        foreach (var claim in identity.FindAll(AccessTokenValidation.RoleClaim).ToList())
        {
            identity.RemoveClaim(claim);
        }
        identity.AddClaims(roles.Select(role => new Claim(AccessTokenValidation.RoleClaim, role)));
    }
}
