using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;
using CertVerify.Api.Auth;
using CertVerify.Api.Certificates;
using CertVerify.Api.Development;
using CertVerify.Api.Ledger;
using CertVerify.Api.MasterData;
using CertVerify.Api.PublicVerify;
using CertVerify.Application;
using CertVerify.Api.Services;
using CertVerify.Api.Setup;
using CertVerify.Application.Common;
using CertVerify.Infrastructure;
using CertVerify.Infrastructure.Signing;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiAuthentication();
builder.Services.AddApiRateLimits(builder.Configuration);
// The public portal calls the API for its visitors and passes their IP in X-Forwarded-For. Only proxies
// in KnownProxies/KnownNetworks are believed (loopback by default), so a visitor cannot fake an IP.
builder.Services.Configure<ForwardedHeadersOptions>(forwarded => forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler();
}

app.UseForwardedHeaders();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapAuthEndpoints();
app.MapMasterDataEndpoints();
app.MapCertificateEndpoints();
app.MapLedgerEndpoints();
app.MapPublicVerifyEndpoints();

await app.SeedAdminAsync();
await app.Services.RegisterSigningKeyAsync();
app.Run();
