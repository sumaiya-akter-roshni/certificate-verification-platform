using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.PublicVerify;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases and their validators.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Singleton);
        services.AddScoped<DraftChecks>();
        services.AddScoped<CreateDraftHandler>();
        services.AddScoped<UpdateDraftHandler>();
        services.AddScoped<DeleteDraftHandler>();
        services.AddScoped<SubmitDraftHandler>();
        services.AddScoped<ApproveCertificateHandler>();
        services.AddScoped<RejectCertificateHandler>();
        services.AddScoped<GetCertificateDocumentHandler>();
        services.AddScoped<VerifyCertificateHandler>();
        return services;
    }
}
