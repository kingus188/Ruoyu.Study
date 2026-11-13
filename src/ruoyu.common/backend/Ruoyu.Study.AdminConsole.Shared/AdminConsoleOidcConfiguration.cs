using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.AdminConsole;

internal sealed class AdminConsoleOidcConfiguration
{
    private AdminConsoleOidcConfiguration(Uri authority, string clientId, string clientSecret, Uri redirectUri, Uri? postLogoutRedirectUri)
    {
        Authority = authority;
        ClientId = clientId;
        ClientSecret = clientSecret;
        RedirectUri = redirectUri;
        PostLogoutRedirectUri = postLogoutRedirectUri;
    }

    internal Uri Authority { get; }
    internal string Issuer => Authority.GetLeftPart(UriPartial.Authority);
    internal string ClientId { get; }
    private string ClientSecret { get; }
    internal Uri RedirectUri { get; }
    internal Uri? PostLogoutRedirectUri { get; }

    internal static AdminConsoleOidcConfiguration? Create(AdminConsoleOptions settings, string? defaultAuthority, AdminConsolePortal portal)
    {
        var authority = HttpUri(Blank(settings.Authority) ?? Blank(defaultAuthority));
        var clientId = Blank(settings.ClientId);
        var secret = Blank(settings.ClientSecret);
        var callback = HttpUri(Blank(settings.RedirectUri));
        var logoutText = Blank(settings.PostLogoutRedirectUri);
        var logout = HttpUri(logoutText);
        if (authority is null || authority.AbsolutePath != "/" || authority.Query.Length != 0
            || clientId is null || secret is null || callback is null
            || callback.AbsolutePath != portal.AuthPrefix + "/callback" || callback.Query.Length != 0
            || (logoutText is not null && (logout is null || logout.AbsolutePath != portal.AuthPrefix + "/logout/return"
                || logout.Query.Length != 0 || logout.GetLeftPart(UriPartial.Authority) != callback.GetLeftPart(UriPartial.Authority))))
            return null;

        return new(authority, clientId, secret, callback, logout);
    }

    internal void Configure(OpenIdConnectOptions options, AdminConsolePortal portal)
    {
        options.Authority = Issuer;
        options.ClientId = ClientId;
        options.ClientSecret = ClientSecret;
        options.RequireHttpsMetadata = Authority.Scheme == "https";
        options.BackchannelHttpHandler = new AuthorityBackchannel(this);
        options.BackchannelTimeout = TimeSpan.FromSeconds(10);
        options.SignInScheme = AdminConsoleDefaults.SessionScheme;
        options.SignOutScheme = AdminConsoleDefaults.SessionScheme;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Disable;
        options.DisableTelemetry = true;
        options.MapInboundClaims = false;
        options.SaveTokens = true;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.CallbackPath = portal.AuthPrefix + "/callback";
        options.SignedOutCallbackPath = portal.AuthPrefix + "/logout/return";
        options.SignedOutRedirectUri = portal.LandingPath;
        options.RemoteSignOutPath = PathString.Empty;
        options.RemoteAuthenticationTimeout = TimeSpan.FromMinutes(5);
        options.EventsType = typeof(AdminConsoleOidcEvents);
        options.ProtocolValidator.NonceLifetime = options.RemoteAuthenticationTimeout;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudience = ClientId,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["JWT"],
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "name",
            RoleClaimType = "role"
        };

        var securePolicy = RedirectUri.Scheme == "https" ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
        // The callback is a top-level GET, so Lax also works on a deliberately HTTP test deployment.
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = securePolicy;
        options.NonceCookie.Name = portal.SessionCookieName + ".Nonce.";
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = securePolicy;
        options.CorrelationCookie.Name = portal.SessionCookieName + ".Correlation.";
    }

    internal bool IsAuthorityEndpoint(string? address) =>
        HttpUri(address) is { } uri && uri.GetLeftPart(UriPartial.Authority) == Issuer;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Uri? HttpUri(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            && uri.Host.Length > 0 && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 ? uri : null;

    private sealed class AuthorityBackchannel(AdminConsoleOidcConfiguration configuration)
        : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!configuration.IsAuthorityEndpoint(request.RequestUri?.AbsoluteUri))
                throw new HttpRequestException("The OIDC endpoint is outside the configured authority.");
            return base.SendAsync(request, cancellationToken);
        }
    }
}
