using CertVerify.AdminPortal.Api;
using CertVerify.WebDefaults;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CertVerify.AdminPortal.Auth;

internal static class PortalAuthSetup
{
    public static IServiceCollection AddPortalAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var apiBaseUrl = configuration["Api:BaseUrl"];
        if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var apiUri))
        {
            throw new InvalidOperationException("Api:BaseUrl is missing or not a full URL.");
        }

        services.AddHttpClient(AuthApi.ClientName, client => client.BaseAddress = apiUri)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false })
            .AddHttpMessageHandler<ForwardedForHandler>();
        services.AddTransient(sp => new AuthApi(sp.GetRequiredService<IHttpClientFactory>().CreateClient(AuthApi.ClientName)));
        services.AddTransient<BearerTokenHandler>();
        services.AddHttpClient<StaffApi>(client => client.BaseAddress = apiUri)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false })
            .AddHttpMessageHandler<ForwardedForHandler>()
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenRefresher>();

        services.AddAuthentication(PortalSession.Scheme)
            .AddCookie(PortalSession.Scheme, cookie =>
            {
                cookie.Cookie.Name = ".CertVerify.Admin";
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                cookie.Cookie.SameSite = SameSiteMode.Strict;
                cookie.LoginPath = "/login";
                cookie.AccessDeniedPath = "/not-found";
                cookie.Events.OnValidatePrincipal = TokenRefresher.ValidatePrincipalAsync;
            });
        services.AddAntiforgery(antiforgery => antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always);
        services.AddAuthorization();
        services.AddCascadingAuthenticationState();

        return services;
    }

    /// <summary>Sign out: ends the API session (refresh token) and the portal cookie.</summary>
    public static void MapLogout(this IEndpointRouteBuilder app) =>
        app.MapPost("/logout", async (HttpContext http, IAntiforgery antiforgery, AuthApi api) =>
        {
            if (!await antiforgery.IsRequestValidAsync(http))
            {
                return Results.BadRequest();
            }

            var session = await http.AuthenticateAsync(PortalSession.Scheme);
            var refreshToken = session.Properties is null ? null : PortalSession.GetRefreshToken(session.Properties);
            if (!string.IsNullOrEmpty(refreshToken))
            {
                await api.LogoutAsync(refreshToken, http.RequestAborted);
            }

            await http.SignOutAsync(PortalSession.Scheme);
            return Results.LocalRedirect("/login");
        }).DisableAntiforgery();
}
