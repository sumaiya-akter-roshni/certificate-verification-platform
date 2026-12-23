using System.Text.Json.Serialization;
using CertVerify.Api.Auditing;
using CertVerify.Api.Auth;
using CertVerify.Api.BulkUploads;
using CertVerify.Api.Certificates;
using CertVerify.Api.Dashboard;
using CertVerify.Api.Documentation;
using CertVerify.Api.Ledger;
using CertVerify.Api.Mapping;
using CertVerify.Api.MasterData;
using CertVerify.Api.PublicVerify;
using CertVerify.Api.Signing;
using CertVerify.Api.Users;
using CertVerify.Application;
using CertVerify.Application.BulkUploads;
using CertVerify.Api.Services;
using CertVerify.Api.Setup;
using CertVerify.Api.Site;
using CertVerify.Application.Common;
using CertVerify.Infrastructure;
using CertVerify.Infrastructure.Signing;
using CertVerify.WebDefaults;

var builder = WebApplication.CreateBuilder(args);

// JSON bodies here are small. An endpoint that takes files raises the limit for its own requests (BulkUploadEndpoints).
const long MaxRequestBytes = 1024 * 1024;

builder.AddWebSecurity();
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = MaxRequestBytes);
builder.Services.Configure<IISServerOptions>(iis => iis.MaxRequestBodySize = MaxRequestBytes); // on a Windows host Kestrel is not used
builder.Services.AddApiDocumentation();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddSingleton<UploadGate>();
builder.Services.AddSingleton<ImportQueue>();
builder.Services.AddSingleton<IImportQueue>(services => services.GetRequiredService<ImportQueue>());
builder.Services.AddSingleton(new ImportSettings(
    builder.Configuration.GetValue("BulkUploads:ImportBatchSize", ImportSettings.DefaultBatchSize),
    TimeSpan.FromSeconds(builder.Configuration.GetValue("BulkUploads:ImportRetrySeconds", ImportSettings.DefaultRetryAfter.TotalSeconds))));
builder.Services.AddSingleton<ApprovalQueue>();
builder.Services.AddSingleton<IApprovalQueue>(services => services.GetRequiredService<ApprovalQueue>());
builder.Services.AddSingleton(new BatchApprovalSettings(
    TimeSpan.FromSeconds(builder.Configuration.GetValue("BulkUploads:ApprovalRetrySeconds", BatchApprovalSettings.DefaultRetryAfter.TotalSeconds))));
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddApplication(typeof(ApiProfile).Assembly);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiAuthentication();
builder.Services.AddApiRateLimits(builder.Configuration);
if (builder.Configuration.GetValue("Ledger:CheckEveryNight", defaultValue: true))
{
    builder.Services.AddHostedService<DailyLedgerCheck>();
}

if (builder.Configuration.GetValue("BulkUploads:ImportInBackground", defaultValue: true))
{
    builder.Services.AddHostedService<BulkImportWorker>();
}

if (builder.Configuration.GetValue("BulkUploads:ApproveInBackground", defaultValue: true))
{
    builder.Services.AddHostedService<BatchApprovalWorker>();
}

var app = builder.Build();

if (DatabaseSetup.IsRequested(args))
{
    await app.SetUpDatabaseAsync();
    return;
}

Func<HttpContext, string> apiPolicy = app.IsDocumented() ? ApiDocumentation.ContentPolicy : ContentPolicies.Api;
app.UseWebSecurity(http => StaticSite.PagePolicy(http) ?? apiPolicy(http));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
if (app.IsDocumented())
{
    app.UseApiDocumentation();
}

app.UseStaticSite();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapAuthEndpoints();
app.MapMasterDataEndpoints();
app.MapCertificateEndpoints();
app.MapBulkUploadEndpoints();
app.MapLedgerEndpoints();
app.MapAuditLogEndpoints();
app.MapDashboardEndpoints();
app.MapUserEndpoints();
app.MapSigningKeyEndpoints();
app.MapPublicVerifyEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.SeedStaffAsync();
}
await app.Services.RegisterSigningKeyWhenTheDatabaseAnswersAsync(app.Configuration.GetValue("Database:StartupRetries", 3));
app.Run();
