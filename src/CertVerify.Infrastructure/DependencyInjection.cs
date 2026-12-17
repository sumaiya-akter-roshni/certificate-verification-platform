using CertVerify.Application.Auditing;
using CertVerify.Infrastructure.Auditing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CertVerify.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "CertVerify";

    /// <summary>
    /// Registers the database and the audit log. The host must also register
    /// <see cref="Application.Common.ICurrentUser"/>.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. Set it with user-secrets or the ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        services.AddDbContext<CertVerifyDbContext>(options => options.UseNpgsql(connectionString));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAuditLog, AuditLogWriter>();

        return services;
    }
}
