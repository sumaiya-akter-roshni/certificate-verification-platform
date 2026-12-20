using CertVerify.PublicPortal.Api;
using CertVerify.PublicPortal.Components;
using CertVerify.WebDefaults;
using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);

builder.AddWebSecurity();
builder.Services.AddAntiforgery(antiforgery => antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always);
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var apiBaseUrl = builder.Configuration["Api:BaseUrl"];
if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var apiUri))
{
    throw new InvalidOperationException("Api:BaseUrl is missing or not a full URL.");
}
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<VerifyApi>(client =>
    {
        client.BaseAddress = apiUri;
        client.Timeout = TimeSpan.FromSeconds(10);
    })
    .AddHttpMessageHandler<ForwardedForHandler>();

var app = builder.Build();

app.UseWebSecurity(ContentPolicies.Portal);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null); // set by UseWebSecurity

app.Run();
