using System.Reflection;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Dashboard;
using CertVerify.Application.PublicVerify;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases, their validators and AutoMapper.</summary>
    /// <param name="mappingAssemblies">Other assemblies with mapping profiles. AutoMapper is set up once, so they must be given here.</param>
    public static IServiceCollection AddApplication(this IServiceCollection services, params Assembly[] mappingAssemblies)
    {
        services.AddAutoMapper(_ => { }, [typeof(DependencyInjection).Assembly, .. mappingAssemblies]);
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Singleton);
        services.AddScoped<DraftChecks>();
        services.AddScoped<CreateDraftHandler>();
        services.AddScoped<UpdateDraftHandler>();
        services.AddScoped<DeleteDraftHandler>();
        services.AddScoped<SubmitDraftHandler>();
        services.AddScoped<ApproveCertificateHandler>();
        services.AddScoped<RejectCertificateHandler>();
        services.AddScoped<RevokeCertificateHandler>();
        services.AddScoped<GetCertificateDocumentHandler>();
        services.AddScoped<VerifyCertificateHandler>();
        services.AddScoped<GetDashboardHandler>();
        return services;
    }
}
