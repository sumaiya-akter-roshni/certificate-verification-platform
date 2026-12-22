using CertVerify.Application.Auditing;
using CertVerify.Application.Auth;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Application.Dashboard;
using CertVerify.Application.MasterData;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;
using CertVerify.Application.PublicVerify;
using CertVerify.Application.Ledger;
using CertVerify.Application.Signing;
using CertVerify.Application.Users;
using CertVerify.Infrastructure.BulkUploads;
using CertVerify.Infrastructure.Certificates;
using CertVerify.Infrastructure.Dashboard;
using CertVerify.Infrastructure.Documents;
using CertVerify.Infrastructure.Email;
using CertVerify.Infrastructure.Ledger;
using CertVerify.Infrastructure.PublicVerify;
using CertVerify.Infrastructure.Signing;
using CertVerify.Infrastructure.Auditing;
using CertVerify.Infrastructure.Identity;
using CertVerify.Infrastructure.MasterData;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CertVerify.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "CertVerify";

    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Registers the database, the audit log and staff login. The host must also register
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

        services.AddDbContext<CertVerifyDbContext>(options => options.UseSqlServer(connectionString));
        services.AddHealthChecks().AddDbContextCheck<CertVerifyDbContext>("database"); // without it the API can do nothing (NFR-REL-03)
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAuditLog, AuditLogWriter>();
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<ILedgerChecks, LedgerChecks>();
        services.AddScoped<IMerkleRoots, MerkleRoots>();
        services.AddScoped<ILedgerAlert, LedgerAlertEmail>();
        services.AddScoped<IMasterDataReader, MasterDataReader>();
        services.AddScoped<IMasterDataRepository, MasterDataRepository>();
        services.AddScoped<ICertificateRepository, CertificateRepository>();
        services.AddScoped<ICertificateReader, CertificateReader>();
        services.AddScoped<ICertificateNumbers, CertificateNumbers>();
        services.AddScoped<ILedgerWriter, LedgerWriter>();
        services.AddScoped<IAuditLogReader, AuditLogReader>();
        services.AddScoped<IDashboardReader, DashboardReader>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<IUploadFileReader, UploadFileReader>();
        services.AddScoped<IBulkUploadRepository, BulkUploadRepository>();
        services.AddScoped<IBulkUploadReader, BulkUploadReader>();
        services.AddScoped<IBatchApprovalRepository, BatchApprovalRepository>();
        services.AddScoped<IBatchApprovalReader, BatchApprovalReader>();
        services.AddOptions<SigningOptions>()
            .Bind(configuration.GetSection(SigningOptions.SectionName))
            .Validate(o => o.HasReadableFingerprints(), "Signing:TrustedFingerprints must be SHA-256 fingerprints (64 hex digits each), separated by commas.")
            .ValidateOnStart();
        services.AddSingleton<LocalSigningKey>();
        services.AddSingleton<TrustedKeys>();
        services.AddScoped<ISigningService, LocalSigningService>();
        services.AddScoped<IIssuedRecordReader, IssuedRecordReader>();
        services.AddScoped<IPublicKeys, PublicKeys>();
        services.AddScoped<ISigningKeys, SigningKeys>();
        services.AddScoped<IVerificationLog, VerificationLogWriter>();
        services.AddOptions<PublicVerifyOptions>().Bind(configuration.GetSection(PublicVerifyOptions.SectionName));
        services.AddSingleton<IQrCodeImages, QrCodeImages>();
        services.AddSingleton<ICertificatePdf, CertificatePdf>();
        services.AddOptions<VerificationLinkOptions>().Bind(configuration.GetSection(VerificationLinkOptions.SectionName));
        services.AddStaffLogin(configuration);

        return services;
    }

    private static void AddStaffLogin(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => o.HasValidSigningKey(), $"Jwt:SigningKey must be at least {JwtOptions.MinimumKeyBytes} bytes. Set it with user-secrets or the Jwt__SigningKey environment variable.")
            .ValidateOnStart();

        services.AddIdentityCore<ApplicationUser>(identity =>
            {
                identity.User.RequireUniqueEmail = true;
                identity.Password.RequiredLength = 10;
                identity.Lockout.AllowedForNewUsers = true;
                identity.Lockout.MaxFailedAccessAttempts = MaxFailedLogins;
                identity.Lockout.DefaultLockoutTimeSpan = LockoutTime;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<CertVerifyDbContext>();

        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IStaffAccounts, StaffAccounts>();
    }
}
