using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace PoshtehStarter.Endpoint.Api.Authentication;

/// <summary>
/// Placeholder authentication scheme generated with --with-identities. It never signs anyone in, so every
/// Identities endpoint answers 401 (closed, never open) until you register your real scheme (JWT bearer,
/// cookie, ...) in Program.cs and delete this class. Use IIdentityCredentialValidator to check passwords in
/// your own login endpoint.
/// </summary>
public sealed class NoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "NotConfigured";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());
}
