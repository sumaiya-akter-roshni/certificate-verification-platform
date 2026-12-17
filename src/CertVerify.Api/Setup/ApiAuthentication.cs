using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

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
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(StaffRoles.SuperAdmin, policy => policy.RequireRole(StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Issuer, policy => policy.RequireRole(StaffRoles.Issuer, StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Approver, policy => policy.RequireRole(StaffRoles.Approver, StaffRoles.SuperAdmin))
            .AddPolicy(StaffRoles.Auditor, policy => policy.RequireRole(StaffRoles.Auditor, StaffRoles.SuperAdmin))
            .AddPolicy(IssuerOrApprover, policy => policy.RequireRole(StaffRoles.Issuer, StaffRoles.Approver, StaffRoles.SuperAdmin));

        return services;
    }
}
