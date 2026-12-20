using CertVerify.AdminPortal.Auth;
using CertVerify.AdminPortal.Components;
using CertVerify.AdminPortal.Downloads;
using CertVerify.WebDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddWebSecurity();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddPortalAuth(builder.Configuration);

var app = builder.Build();

app.UseWebSecurity(ContentPolicies.Portal);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<ApiSessionEndedMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapLogout();
app.MapCertificateDownloads();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null); // set by UseWebSecurity

app.Run();
