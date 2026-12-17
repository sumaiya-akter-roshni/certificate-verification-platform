using CertVerify.Api.Auth;
using CertVerify.Application.Certificates;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Certificates;

/// <summary>Certificate endpoints (docs/05_API_Design.md section 2.4).</summary>
internal static class CertificateEndpoints
{
    public sealed record CreatedResponse(Guid Id, string Status);

    public static IEndpointRouteBuilder MapCertificateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/certificates").WithTags("Certificates");

        group.MapPost("", CreateDraftAsync).RequireAuthorization(StaffRoles.Issuer);

        return app;
    }

    private static async Task<IResult> CreateDraftAsync(CreateDraftCommand command, CreateDraftHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return result.Status switch
        {
            CreateDraftStatus.Created => TypedResults.Created($"/api/v1/certificates/{result.Id}", new CreatedResponse(result.Id!.Value, "Draft")),
            CreateDraftStatus.DuplicateRoll => ApiProblems.DuplicateRoll(result.Message!),
            _ => ApiProblems.Validation(result.Errors!),
        };
    }
}
