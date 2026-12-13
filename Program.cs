using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;

var builder = WebApplication.CreateBuilder(args);

var allowedDomains = builder.Configuration
    .GetSection("Auth:AllowedEmailDomains")
    .Get<string[]>() ?? ["iskolarngbayan.pup.edu.ph"];

builder.Services.AddControllersWithViews();

builder.Services
    .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));

builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
});

builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    var prevOnRedirect = options.Events.OnRedirectToIdentityProvider;
    options.Events.OnRedirectToIdentityProvider = async context =>
    {
        if (prevOnRedirect is not null)
        {
            await prevOnRedirect(context);
        }

        context.ProtocolMessage.Prompt = "select_account";
        if (allowedDomains.Length > 0)
        {
            context.ProtocolMessage.DomainHint = allowedDomains[0];
        }
    };

    var prevOnTokenValidated = options.Events.OnTokenValidated;
    options.Events.OnTokenValidated = async context =>
    {
        if (prevOnTokenValidated is not null)
        {
            await prevOnTokenValidated(context);
        }

        if (context.Result?.Handled == true)
        {
            return;
        }

        var email = ExtractEmail(context.Principal);
        if (!IsAllowedSchoolEmail(email, allowedDomains))
        {
            var mode = GetAuthMode(context.Properties);
            context.HandleResponse();
            context.Response.Redirect(BuildLoginErrorUrl("invalid_domain", mode));
            return;
        }

        if (context.Principal?.Identity is ClaimsIdentity identity &&
            !string.IsNullOrWhiteSpace(email) &&
            !identity.HasClaim(c => c.Type == ClaimTypes.Email))
        {
            identity.AddClaim(new Claim(ClaimTypes.Email, email));
        }
    };

    var prevOnRemoteFailure = options.Events.OnRemoteFailure;
    options.Events.OnRemoteFailure = async context =>
    {
        var mode = GetAuthMode(context.Properties);
        var errorCode = context.Failure?.Message.Contains("access_denied", StringComparison.OrdinalIgnoreCase) == true
            ? "cancelled"
            : "auth_failed";

        context.HandleResponse();
        context.Response.Redirect(BuildLoginErrorUrl(errorCode, mode));

        if (prevOnRemoteFailure is not null)
        {
            await Task.CompletedTask;
        }
    };
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();

static string? ExtractEmail(ClaimsPrincipal? principal) =>
    principal?.FindFirstValue("preferred_username")
    ?? principal?.FindFirstValue("email")
    ?? principal?.FindFirstValue(ClaimTypes.Email)
    ?? principal?.FindFirstValue(ClaimTypes.Upn)
    ?? principal?.FindFirstValue("upn");

static bool IsAllowedSchoolEmail(string? email, string[] allowedDomains)
{
    if (string.IsNullOrWhiteSpace(email))
    {
        return false;
    }

    var trimmed = email.Trim();
    var atIndex = trimmed.IndexOf('@');
    if (atIndex <= 0 || atIndex != trimmed.LastIndexOf('@') || atIndex == trimmed.Length - 1)
    {
        return false;
    }

    var domain = trimmed[(atIndex + 1)..];
    return allowedDomains.Any(allowed => string.Equals(domain, allowed, StringComparison.OrdinalIgnoreCase));
}

static string? GetAuthMode(AuthenticationProperties? properties) =>
    properties is not null && properties.Items.TryGetValue("auth_mode", out var mode)
        ? mode
        : null;

static string BuildLoginErrorUrl(string errorCode, string? mode)
{
    var normalizedMode = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase) ? "signup" : "signin";
    return $"/Account/Login?error={Uri.EscapeDataString(errorCode)}&mode={normalizedMode}";
}
