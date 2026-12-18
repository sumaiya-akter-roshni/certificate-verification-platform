namespace CertVerify.AdminPortal.Api;

/// <summary>
/// The API answered 401: the access token in the portal cookie is no longer accepted (for example the
/// JWT signing key changed or the account was turned off) and the silent refresh did not help.
/// <see cref="Auth.ApiSessionEndedMiddleware"/> turns it into a sign-out and a trip to the login page.
/// </summary>
public sealed class ApiUnauthorizedException(string requestPath)
    : Exception($"The API refused the portal's access token (401) for {requestPath}.");
